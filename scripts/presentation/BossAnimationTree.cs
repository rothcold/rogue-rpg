using System;
using System.Collections.Generic;
using Godot;

namespace ShiftingArena.Presentation;

/// <summary>
/// Maps the mini-boss gameplay states onto its independent melee and ranged
/// silhouette structures. Gameplay timers remain authoritative.
/// </summary>
public partial class BossAnimationTree : AnimationTree
{
    private static readonly string[] RequiredClips =
    [
        "idle",
        "move",
        "melee_windup",
        "melee_attack",
        "ranged_windup",
        "ranged_fire",
        "hurt",
        "death",
    ];
    private static AnimationNodeBlendTree? _sharedGraph;

    public bool ContractReady { get; private set; }
    public string[] MissingClips { get; private set; } = [];

    public override void _Ready()
    {
        var player = FindAnimationPlayer(GetParent());
        if (player is null)
        {
            GD.PushError("BossAnimationTree could not find the imported AnimationPlayer.");
            return;
        }

        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var name in player.GetAnimationList())
        {
            names.Add(name.ToString());
        }
        var missing = new List<string>();
        foreach (var required in RequiredClips)
        {
            if (!names.Contains(required))
            {
                missing.Add(required);
            }
        }
        MissingClips = missing.ToArray();
        if (MissingClips.Length > 0)
        {
            GD.PushError($"BossAnimationTree missing clips: {string.Join(", ", MissingClips)}.");
            return;
        }

        EnableVertexColors(GetParent());
        foreach (var name in player.GetAnimationList())
        {
            player.GetAnimation(name).LoopMode =
                name.ToString() is "idle" or "move"
                    ? Animation.LoopModeEnum.Linear
                    : Animation.LoopModeEnum.None;
        }
        AnimPlayer = GetPathTo(player);
        TreeRoot = _sharedGraph ??= BuildGraph();
        Active = true;
        ContractReady = true;
        Set("parameters/base_state/transition_request", "idle");
        Set("parameters/move_speed/scale", 1.0f);
    }

    public override void _ExitTree()
    {
        Active = false;
        TreeRoot = null;
    }

    private static AnimationNodeBlendTree BuildGraph()
    {
        var graph = new AnimationNodeBlendTree();
        graph.AddNode("idle", Clip("idle"), new Vector2(-520.0f, -280.0f));
        graph.AddNode("move", Clip("move"), new Vector2(-520.0f, -160.0f));
        graph.AddNode("move_speed", new AnimationNodeTimeScale(), new Vector2(-300.0f, -160.0f));
        graph.ConnectNode("move_speed", 0, "move");
        foreach (var name in new[]
                 {
                     "melee_windup", "melee_attack", "ranged_windup", "hurt", "death",
                 })
        {
            graph.AddNode(name, Clip(name));
        }

        var stateNames = new[]
        {
            "idle", "move", "melee_windup", "melee_attack", "ranged_windup", "hurt", "death",
        };
        var transition = new AnimationNodeTransition
        {
            InputCount = stateNames.Length,
            XfadeTime = 0.0,
            AllowTransitionToSelf = false,
        };
        for (var index = 0; index < stateNames.Length; index++)
        {
            transition.SetInputName(index, stateNames[index]);
            transition.SetInputReset(index, true);
        }
        graph.AddNode("base_state", transition, new Vector2(60.0f, -80.0f));
        for (var index = 0; index < stateNames.Length; index++)
        {
            graph.ConnectNode(
                "base_state",
                index,
                stateNames[index] == "move" ? "move_speed" : stateNames[index]);
        }

        graph.AddNode("ranged_fire", Clip("ranged_fire"), new Vector2(-120.0f, 300.0f));
        var oneShot = new AnimationNodeOneShot
        {
            MixMode = AnimationNodeOneShot.MixModeEnum.Add,
            FadeInTime = 0.0,
            FadeOutTime = 0.06,
        };
        graph.AddNode("one_shot", oneShot, new Vector2(340.0f, 0.0f));
        graph.ConnectNode("one_shot", 0, "base_state");
        graph.ConnectNode("one_shot", 1, "ranged_fire");

        graph.AddNode("hit_reaction_hurt", Clip("hurt"), new Vector2(200.0f, 320.0f));
        var hitReaction = new AnimationNodeOneShot
        {
            MixMode = AnimationNodeOneShot.MixModeEnum.Blend,
            FadeInTime = 0.02,
            FadeOutTime = 0.08,
        };
        graph.AddNode("hit_reaction", hitReaction, new Vector2(580.0f, 0.0f));
        graph.ConnectNode("hit_reaction", 0, "one_shot");
        graph.ConnectNode("hit_reaction", 1, "hit_reaction_hurt");
        graph.ConnectNode("output", 0, "hit_reaction");
        return graph;
    }

    private static AnimationNodeAnimation Clip(string name) =>
        new() { Animation = name };

    private static void EnableVertexColors(Node node)
    {
        if (node is MeshInstance3D mesh && mesh.Mesh is not null)
        {
            for (var surface = 0; surface < mesh.Mesh.GetSurfaceCount(); surface++)
            {
                if (mesh.Mesh.SurfaceGetMaterial(surface) is BaseMaterial3D material)
                {
                    material.VertexColorUseAsAlbedo = true;
                }
            }
        }
        foreach (var child in node.GetChildren())
        {
            EnableVertexColors(child);
        }
    }

    private static AnimationPlayer? FindAnimationPlayer(Node node)
    {
        if (node is AnimationPlayer player)
        {
            return player;
        }
        foreach (var child in node.GetChildren())
        {
            var found = FindAnimationPlayer(child);
            if (found is not null)
            {
                return found;
            }
        }
        return null;
    }
}
