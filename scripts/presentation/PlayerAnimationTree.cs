using System;
using System.Collections.Generic;
using Godot;
using ShiftingArena.Actors.Player;

namespace ShiftingArena.Presentation;

/// <summary>
/// Builds the player-specific blend graph around the stable imported clip
/// contract. Gameplay remains authoritative; this node only consumes the
/// parameters written by <see cref="VisualStateDriver"/>.
///
/// Also owns melee boundary timing. Godot's blend-tree transition nodes do
/// not expose a queryable playback position, so a dedicated physics-mode
/// <see cref="AnimationPlayer"/> mirrors the requested clip purely to poll
/// its <c>CurrentAnimationPosition</c> against the active
/// <see cref="MeleeAttackWindowSpec"/>. Its root points at an inert sibling
/// node so its tracks never touch the real skeleton.
/// </summary>
public partial class PlayerAnimationTree : AnimationTree
{
    private const float PositionToleranceSeconds = 1.0f / 60.0f;
    private const float WatchdogToleranceSeconds = 6.0f / 60.0f;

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

    private AnimationPlayer? _meleeTimingPlayer;
    private ulong _nextMeleeGeneration = 1;
    private ulong _activeMeleeGeneration;
    private MeleeAttackWindowSpec? _activeMeleeSpec;
    private bool _meleeBeginCrossed;
    private bool _meleeEndCrossed;
    private float _lastPolledMeleePositionSeconds;
    private float _meleeElapsedPhysicsSeconds;

    public bool ContractReady { get; private set; }
    public string[] MissingClips { get; private set; } = [];

    /// <summary>
    /// Raised once per accepted physics-position boundary crossing for the
    /// active melee generation. Consumers must validate <see cref="MeleeBoundaryEvent.Generation"/>
    /// and <see cref="MeleeBoundaryEvent.Kind"/> against their own expected
    /// sequence before acting on it.
    /// </summary>
    public event Action<MeleeBoundaryEvent>? MeleeBoundaryCrossed;

    /// <summary>
    /// Raised when the active melee generation cannot deliver a reliable
    /// position (missing clip, playback stopped early, position regressed,
    /// or the spec-derived watchdog expired before the End boundary). The
    /// caller must fall back to its static hitbox path for that attack.
    /// </summary>
    public event Action<ulong>? MeleePlaybackUnavailable;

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
        CallbackModeProcess = AnimationCallbackModeProcess.Physics;
        ContractReady = true;

        Set("parameters/base_state/transition_request", "idle");
        Set("parameters/one_shot_state/transition_request", "whirl_second_hit");
        Set("parameters/move/blend_position", Vector2.Up);
        Set("parameters/move_speed/scale", 1.0f);

        _meleeTimingPlayer = BuildMeleeTimingPlayer(animationPlayer, this);
    }

    public override void _ExitTree()
    {
        Active = false;
        TreeRoot = null;
        _meleeTimingPlayer = null;
    }

    public override void _PhysicsProcess(double delta)
    {
        PollMeleeBoundaries((float)delta);
    }

    /// <summary>
    /// Allocates a new playback generation and starts the melee timing
    /// player on <paramref name="spec"/>'s clip. Any previously active
    /// generation is discarded without emitting further boundary events.
    /// Returns false (no generation allocated) when the clip cannot be
    /// played, so the caller must use its static fallback for this attack.
    /// </summary>
    public bool TryRequestMeleePlayback(MeleeAttackWindowSpec spec, out ulong generation)
    {
        generation = 0;
        if (!ContractReady || _meleeTimingPlayer is null || !_meleeTimingPlayer.HasAnimation(spec.ClipName))
        {
            return false;
        }

        _meleeTimingPlayer.Stop();
        _meleeTimingPlayer.Play(spec.ClipName, customBlend: 0.0);
        if (!_meleeTimingPlayer.IsPlaying())
        {
            return false;
        }

        generation = _nextMeleeGeneration++;
        _activeMeleeGeneration = generation;
        _activeMeleeSpec = spec;
        _meleeBeginCrossed = false;
        _meleeEndCrossed = false;
        _lastPolledMeleePositionSeconds = 0.0f;
        _meleeElapsedPhysicsSeconds = 0.0f;
        return true;
    }

    /// <summary>
    /// Cancels <paramref name="generation"/> if it is still active. No-op
    /// for a stale or already-closed generation.
    /// </summary>
    public void CancelMeleePlayback(ulong generation)
    {
        if (_activeMeleeSpec is null || generation != _activeMeleeGeneration)
        {
            return;
        }

        _meleeTimingPlayer?.Stop();
        ClearActiveMelee();
    }

    /// <summary>
    /// Freezes or resumes the melee timing player's playback speed for
    /// watchdog test fixtures. Production code never calls this.
    /// </summary>
    internal void SetMeleeTimingSpeedScaleForTest(float scale)
    {
        if (_meleeTimingPlayer is not null)
        {
            _meleeTimingPlayer.SpeedScale = scale;
        }
    }

    private void PollMeleeBoundaries(float delta)
    {
        var spec = _activeMeleeSpec;
        var timingPlayer = _meleeTimingPlayer;
        if (spec is null || timingPlayer is null)
        {
            return;
        }

        // Elapsed physics time is the watchdog clock, not the polled
        // position: a stalled or unavailable position must not be able to
        // prevent its own watchdog from firing.
        _meleeElapsedPhysicsSeconds += delta;
        if (!_meleeEndCrossed && _meleeElapsedPhysicsSeconds > spec.EndSeconds + WatchdogToleranceSeconds)
        {
            FailActiveMeleePlayback();
            return;
        }

        if (!timingPlayer.IsPlaying())
        {
            FailActiveMeleePlayback();
            return;
        }

        var position = (float)timingPlayer.CurrentAnimationPosition;
        if (position + PositionToleranceSeconds < _lastPolledMeleePositionSeconds)
        {
            FailActiveMeleePlayback();
            return;
        }
        _lastPolledMeleePositionSeconds = position;

        if (!_meleeBeginCrossed && position >= spec.BeginSeconds - PositionToleranceSeconds)
        {
            _meleeBeginCrossed = true;
            RaiseMeleeBoundary(MeleeBoundaryType.Begin, position);
        }

        if (_meleeBeginCrossed && !_meleeEndCrossed && position >= spec.EndSeconds - PositionToleranceSeconds)
        {
            _meleeEndCrossed = true;
            RaiseMeleeBoundary(MeleeBoundaryType.End, position);
        }
    }

    private void RaiseMeleeBoundary(MeleeBoundaryType boundary, float position)
    {
        var generation = _activeMeleeGeneration;
        var kind = _activeMeleeSpec!.Kind;
        if (boundary == MeleeBoundaryType.End)
        {
            ClearActiveMelee();
        }
        MeleeBoundaryCrossed?.Invoke(new MeleeBoundaryEvent(generation, kind, boundary, position));
    }

    private void FailActiveMeleePlayback()
    {
        var generation = _activeMeleeGeneration;
        _meleeTimingPlayer?.Stop();
        ClearActiveMelee();
        MeleePlaybackUnavailable?.Invoke(generation);
    }

    private void ClearActiveMelee()
    {
        _activeMeleeSpec = null;
        _meleeBeginCrossed = false;
        _meleeEndCrossed = false;
    }

    private static AnimationPlayer BuildMeleeTimingPlayer(AnimationPlayer sourceAnimationPlayer, Node owner)
    {
        var inertRoot = new Node3D { Name = "MeleeTimingRoot" };
        var timingPlayer = new AnimationPlayer
        {
            Name = "MeleeTimingPlayer",
            CallbackModeProcess = AnimationCallbackModeProcess.Physics,
        };
        owner.AddChild(inertRoot);
        owner.AddChild(timingPlayer);
        timingPlayer.RootNode = timingPlayer.GetPathTo(inertRoot);

        // Tracks still need to resolve to something so the mixer does not
        // spam "couldn't resolve track" warnings on every accepted attack.
        // Mirroring bone names (no meshes, invisible) lets tracks apply to
        // a shadow skeleton nobody renders instead of the real one.
        var sourceRoot = sourceAnimationPlayer.GetNodeOrNull(sourceAnimationPlayer.RootNode);
        if (sourceRoot is not null)
        {
            MirrorSkeletonsForTiming(sourceRoot, inertRoot);
        }

        foreach (var libraryName in sourceAnimationPlayer.GetAnimationLibraryList())
        {
            timingPlayer.AddAnimationLibrary(libraryName, sourceAnimationPlayer.GetAnimationLibrary(libraryName));
        }
        return timingPlayer;
    }

    private static void MirrorSkeletonsForTiming(Node sourceRoot, Node timingRoot)
    {
        foreach (var descendant in CollectDescendants(sourceRoot))
        {
            if (descendant is not Skeleton3D sourceSkeleton)
            {
                continue;
            }

            var relativePath = sourceRoot.GetPathTo(sourceSkeleton);
            var parent = timingRoot;
            for (var segment = 0; segment < relativePath.GetNameCount() - 1; segment++)
            {
                var segmentName = relativePath.GetName(segment);
                var next = parent.GetNodeOrNull(new NodePath(segmentName));
                if (next is null)
                {
                    next = new Node3D { Name = segmentName };
                    parent.AddChild(next);
                }
                parent = next;
            }

            var shadowSkeleton = new Skeleton3D
            {
                Name = relativePath.GetName(relativePath.GetNameCount() - 1),
            };
            parent.AddChild(shadowSkeleton);
            for (var bone = 0; bone < sourceSkeleton.GetBoneCount(); bone++)
            {
                shadowSkeleton.AddBone(sourceSkeleton.GetBoneName(bone));
                shadowSkeleton.SetBoneParent(bone, sourceSkeleton.GetBoneParent(bone));
                shadowSkeleton.SetBoneRest(bone, sourceSkeleton.GetBoneRest(bone));
            }
        }
    }

    private static IEnumerable<Node> CollectDescendants(Node node)
    {
        foreach (var child in node.GetChildren())
        {
            yield return child;
            foreach (var descendant in CollectDescendants(child))
            {
                yield return descendant;
            }
        }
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
