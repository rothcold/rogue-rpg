using System;
using System.Collections.Generic;
using Godot;

namespace ShiftingArena.Presentation;

/// <summary>
/// Builds the shooter-specific animation interface around the shared stable
/// clip names. Gameplay timers remain authoritative.
/// </summary>
public partial class ShooterAnimationTree : AnimationTree
{
    private static readonly string[] RequiredClips =
    [
        "idle",
        "move",
        "aim",
        "fire",
        "hurt",
        "death",
    ];
    private static AnimationNodeBlendTree? _sharedGraph;

    public bool ContractReady { get; private set; }
    public string[] MissingClips { get; private set; } = [];

    public override void _Ready()
    {
        var animationPlayer = FindAnimationPlayer(GetParent());
        if (animationPlayer is null)
        {
            GD.PushError("ShooterAnimationTree could not find the imported AnimationPlayer.");
            return;
        }

        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var animationName in animationPlayer.GetAnimationList())
        {
            names.Add(animationName.ToString());
        }
        var missing = new List<string>();
        foreach (var requiredClip in RequiredClips)
        {
            if (!names.Contains(requiredClip))
            {
                missing.Add(requiredClip);
            }
        }
        MissingClips = missing.ToArray();
        if (MissingClips.Length > 0)
        {
            GD.PushError(
                $"ShooterAnimationTree is missing imported clips: {string.Join(", ", MissingClips)}.");
            return;
        }

        EnableImportedVertexColors(GetParent());
        ConfigureLoopModes(animationPlayer);
        AnimPlayer = GetPathTo(animationPlayer);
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
        graph.AddNode("idle", Clip("idle"), new Vector2(-500.0f, -240.0f));
        graph.AddNode("move", Clip("move"), new Vector2(-500.0f, -100.0f));
        graph.AddNode("move_speed", new AnimationNodeTimeScale(), new Vector2(-280.0f, -100.0f));
        graph.ConnectNode("move_speed", 0, "move");
        graph.AddNode("aim", Clip("aim"), new Vector2(-500.0f, 40.0f));
        graph.AddNode("hurt", Clip("hurt"), new Vector2(-500.0f, 180.0f));
        graph.AddNode("death", Clip("death"), new Vector2(-500.0f, 320.0f));

        var baseState = new AnimationNodeTransition
        {
            InputCount = 5,
            XfadeTime = 0.06,
            AllowTransitionToSelf = false,
        };
        var inputs = new[]
        {
            ("idle", "idle"),
            ("move", "move_speed"),
            ("aim", "aim"),
            ("hurt", "hurt"),
            ("death", "death"),
        };
        for (var index = 0; index < inputs.Length; index++)
        {
            baseState.SetInputName(index, inputs[index].Item1);
            baseState.SetInputReset(index, true);
        }
        graph.AddNode("base_state", baseState, new Vector2(0.0f, 0.0f));
        for (var index = 0; index < inputs.Length; index++)
        {
            graph.ConnectNode("base_state", index, inputs[index].Item2);
        }

        graph.AddNode("fire", Clip("fire"), new Vector2(-100.0f, 320.0f));
        var oneShot = new AnimationNodeOneShot
        {
            MixMode = AnimationNodeOneShot.MixModeEnum.Add,
            FadeInTime = 0.02,
            FadeOutTime = 0.06,
        };
        graph.AddNode("one_shot", oneShot, new Vector2(320.0f, 0.0f));
        graph.ConnectNode("one_shot", 0, "base_state");
        graph.ConnectNode("one_shot", 1, "fire");

        graph.AddNode("hit_reaction_hurt", Clip("hurt"), new Vector2(180.0f, 320.0f));
        var hitReaction = new AnimationNodeOneShot
        {
            MixMode = AnimationNodeOneShot.MixModeEnum.Blend,
            FadeInTime = 0.02,
            FadeOutTime = 0.08,
        };
        graph.AddNode("hit_reaction", hitReaction, new Vector2(560.0f, 0.0f));
        graph.ConnectNode("hit_reaction", 0, "one_shot");
        graph.ConnectNode("hit_reaction", 1, "hit_reaction_hurt");
        graph.ConnectNode("output", 0, "hit_reaction");
        return graph;
    }

    private static AnimationNodeAnimation Clip(string animationName)
    {
        return new AnimationNodeAnimation { Animation = animationName };
    }

    private static void ConfigureLoopModes(AnimationPlayer animationPlayer)
    {
        foreach (var animationName in animationPlayer.GetAnimationList())
        {
            var name = animationName.ToString();
            animationPlayer.GetAnimation(animationName).LoopMode =
                name is "idle" or "move"
                    ? Animation.LoopModeEnum.Linear
                    : Animation.LoopModeEnum.None;
        }
    }

    private static void EnableImportedVertexColors(Node node)
    {
        if (node is MeshInstance3D meshInstance && meshInstance.Mesh is not null)
        {
            for (var surface = 0; surface < meshInstance.Mesh.GetSurfaceCount(); surface++)
            {
                if (meshInstance.Mesh.SurfaceGetMaterial(surface) is BaseMaterial3D material)
                {
                    material.VertexColorUseAsAlbedo = true;
                }
            }
        }
        foreach (var child in node.GetChildren())
        {
            EnableImportedVertexColors(child);
        }
    }

    private static AnimationPlayer? FindAnimationPlayer(Node node)
    {
        if (node is AnimationPlayer animationPlayer)
        {
            return animationPlayer;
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
