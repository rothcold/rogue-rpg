using System;
using System.Collections.Generic;
using Godot;

namespace ShiftingArena.Presentation;

/// <summary>
/// Builds the player-specific blend graph around the stable imported clip
/// contract. Gameplay remains authoritative; this node only consumes the
/// parameters written by <see cref="VisualStateDriver"/>.
/// </summary>
public partial class PlayerAnimationTree : AnimationTree
{
    private static readonly string[] RequiredClips =
    [
        "idle",
        "move_fwd",
        "move_back",
        "move_strafe_l",
        "move_strafe_r",
        "attack",
        "attack_piercing",
        "roll",
        "hurt",
        "death",
        "whirl_second_hit",
        "aftershock_burst",
    ];
    private static AnimationNodeBlendTree? _sharedGraph;

    public bool ContractReady { get; private set; }
    public string[] MissingClips { get; private set; } = [];

    public override void _Ready()
    {
        var animationPlayer = FindAnimationPlayer(GetParent());
        if (animationPlayer is null)
        {
            GD.PushError("PlayerAnimationTree could not find the imported AnimationPlayer.");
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
                $"PlayerAnimationTree is missing imported clips: {string.Join(", ", MissingClips)}.");
            return;
        }

        EnableImportedVertexColors(GetParent());
        ConfigureLoopModes(animationPlayer);
        AnimPlayer = GetPathTo(animationPlayer);
        TreeRoot = _sharedGraph ??= BuildGraph();
        Active = true;
        ContractReady = true;

        Set("parameters/base_state/transition_request", "idle");
        Set("parameters/one_shot_state/transition_request", "whirl_second_hit");
        Set("parameters/move/blend_position", Vector2.Up);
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
        graph.AddNode("idle", Clip("idle"), new Vector2(-600.0f, -300.0f));

        var move = new AnimationNodeBlendSpace2D
        {
            AutoTriangles = true,
            MinSpace = new Vector2(-1.0f, -1.0f),
            MaxSpace = new Vector2(1.0f, 1.0f),
            BlendMode = AnimationNodeBlendSpace2D.BlendModeEnum.Interpolated,
            SyncMode = AnimationNodeBlendSpace2D.SyncModeEnum.CyclicConstant,
            CyclicLength = 16.0f / 30.0f,
            XLabel = "strafe",
            YLabel = "forward",
        };
        move.AddBlendPoint(Clip("move_fwd"), Vector2.Up, -1, "move_fwd");
        move.AddBlendPoint(Clip("move_back"), Vector2.Down, -1, "move_back");
        move.AddBlendPoint(Clip("move_strafe_l"), Vector2.Left, -1, "move_strafe_l");
        move.AddBlendPoint(Clip("move_strafe_r"), Vector2.Right, -1, "move_strafe_r");
        graph.AddNode("move", move, new Vector2(-600.0f, -130.0f));

        graph.AddNode("move_speed", new AnimationNodeTimeScale(), new Vector2(-360.0f, -130.0f));
        graph.ConnectNode("move_speed", 0, "move");

        foreach (var clipName in new[] { "attack", "attack_piercing", "roll", "hurt", "death" })
        {
            graph.AddNode(clipName, Clip(clipName));
        }

        var baseState = new AnimationNodeTransition
        {
            InputCount = 7,
            XfadeTime = 0.0,
            AllowTransitionToSelf = false,
        };
        var baseInputs = new[]
        {
            ("idle", "idle"),
            ("move", "move_speed"),
            ("attack", "attack"),
            ("attack_piercing", "attack_piercing"),
            ("roll", "roll"),
            ("hurt", "hurt"),
            ("death", "death"),
        };
        for (var index = 0; index < baseInputs.Length; index++)
        {
            baseState.SetInputName(index, baseInputs[index].Item1);
            baseState.SetInputReset(index, true);
        }
        graph.AddNode("base_state", baseState, new Vector2(40.0f, -120.0f));
        for (var index = 0; index < baseInputs.Length; index++)
        {
            graph.ConnectNode("base_state", index, baseInputs[index].Item2);
        }

        graph.AddNode("whirl_second_hit", Clip("whirl_second_hit"), new Vector2(-320.0f, 260.0f));
        graph.AddNode("aftershock_burst", Clip("aftershock_burst"), new Vector2(-320.0f, 390.0f));
        var oneShotState = new AnimationNodeTransition
        {
            InputCount = 2,
            XfadeTime = 0.02,
            AllowTransitionToSelf = true,
        };
        oneShotState.SetInputName(0, "whirl_second_hit");
        oneShotState.SetInputName(1, "aftershock_burst");
        oneShotState.SetInputReset(0, true);
        oneShotState.SetInputReset(1, true);
        graph.AddNode("one_shot_state", oneShotState, new Vector2(-60.0f, 310.0f));
        graph.ConnectNode("one_shot_state", 0, "whirl_second_hit");
        graph.ConnectNode("one_shot_state", 1, "aftershock_burst");

        var oneShot = new AnimationNodeOneShot
        {
            MixMode = AnimationNodeOneShot.MixModeEnum.Add,
            FadeInTime = 0.03,
            FadeOutTime = 0.06,
        };
        graph.AddNode("one_shot", oneShot, new Vector2(300.0f, 0.0f));
        graph.ConnectNode("one_shot", 0, "base_state");
        graph.ConnectNode("one_shot", 1, "one_shot_state");
        graph.ConnectNode("output", 0, "one_shot");
        return graph;
    }

    private static AnimationNodeAnimation Clip(string animationName)
    {
        return new AnimationNodeAnimation
        {
            Animation = animationName,
        };
    }

    private static void ConfigureLoopModes(AnimationPlayer animationPlayer)
    {
        var looping = new HashSet<string>(StringComparer.Ordinal)
        {
            "idle",
            "move_fwd",
            "move_back",
            "move_strafe_l",
            "move_strafe_r",
        };
        foreach (var animationName in animationPlayer.GetAnimationList())
        {
            var animation = animationPlayer.GetAnimation(animationName);
            animation.LoopMode = looping.Contains(animationName.ToString())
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
