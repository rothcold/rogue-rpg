using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using ShiftingArena.Actors.Player;
using ShiftingArena.Combat;
using ShiftingArena.Encounters;
using ShiftingArena.Enemies;
using ShiftingArena.Presentation;
using ShiftingArena.Run;

namespace ShiftingArena.Tests.Integration;

/// <summary>
/// Samples the authored weapon-tip socket against the gameplay range during
/// every physics frame of the active interval. G4 covers the player base,
/// Piercing thrust, Whirling second pass, chaser attacks, and boss melee.
/// </summary>
public partial class GXWeaponAlignmentSmoke : Node
{
    private const float MaximumAlignmentErrorMeters = 0.25f;
    private const float AngularToleranceDegrees = 1.0f;
    private const float MinimumVisibleTipTravelMeters = 0.5f;

    /// <summary>
    /// Minimum planar sweep for a slashing attack. The authored base slash
    /// sweeps ~139 deg; this floor leaves headroom for retiming while still
    /// rejecting the ~19 deg forward poke this gate previously accepted.
    /// </summary>
    private const float MinimumSlashArcDegrees = 90.0f;

    /// <summary>Minimum planar sweep for the Whirling second pass.</summary>
    private const float MinimumWhirlArcDegrees = 60.0f;

    private readonly List<long> _diagnosticMethodTokens = [];
    private readonly List<ulong> _diagnosticMethodPhysicsFrames = [];
    private int _diagnosticPlaybackStarts;

    public override async void _Ready()
    {
        var arguments = OS.GetCmdlineUserArgs();
        var runAlignment = Array.Exists(arguments, value => value == "--gx-alignment-smoke");
        var runAttackDiagnostic = Array.Exists(
            arguments,
            value => value == "--attack-action-diagnostic");
        if (!runAlignment && !runAttackDiagnostic)
        {
            return;
        }

        ProcessMode = ProcessModeEnum.Always;
        try
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            if (runAttackDiagnostic)
            {
                await RunAttackActionDiagnostic();
                GetTree().Quit(0);
                return;
            }

            var controller = GetNode<RunController>("../RunController");
            GetNode<EncounterController>("../EncounterController").ProcessMode =
                ProcessModeEnum.Disabled;
            controller.RequestStart();
            await WaitFor(
                () => controller.CurrentPhase == RunPhase.ActI,
                10,
                "Alignment smoke did not enter ACT I.");

            var baseOverlap = await SamplePlayerBladeOverlap(
                "player_base", MutationId.None, secondPass: false);
            var piercingOverlap = await SamplePlayerBladeOverlap(
                "player_piercing", MutationId.Piercing, secondPass: false);
            var whirlingFirstOverlap = await SamplePlayerBladeOverlap(
                "player_whirling_first", MutationId.WhirlingBlade, secondPass: false);
            var whirlingSecondOverlap = await SamplePlayerBladeOverlap(
                "player_whirling_second", MutationId.WhirlingBlade, secondPass: true);

            var (chaserBaseSamples, chaserBaseMaximumError, chaserBaseMinimumDirectionDot) =
                await SampleChaserAttack(false);
            var (chaserSweepSamples, chaserSweepMaximumError, chaserSweepMinimumDirectionDot) =
                await SampleChaserAttack(true);
            var (bossSamples, bossMaximumError, bossMinimumDirectionDot) =
                await SampleBossMeleeAttack();
            GD.Print(
                "GX_ALIGNMENT_PASS " +
                FormatBladeOverlap(baseOverlap) + " " +
                FormatBladeOverlap(piercingOverlap) + " " +
                FormatBladeOverlap(whirlingFirstOverlap) + " " +
                FormatBladeOverlap(whirlingSecondOverlap) + " " +
                $"chaser_base_samples={chaserBaseSamples} " +
                $"chaser_base_max_error_m={chaserBaseMaximumError:0.###} " +
                $"chaser_base_min_direction_dot={chaserBaseMinimumDirectionDot:0.###} " +
                $"chaser_sweep_samples={chaserSweepSamples} " +
                $"chaser_sweep_max_error_m={chaserSweepMaximumError:0.###} " +
                $"chaser_sweep_min_direction_dot={chaserSweepMinimumDirectionDot:0.###} " +
                $"boss_melee_samples={bossSamples} " +
                $"boss_melee_max_error_m={bossMaximumError:0.###} " +
                $"boss_melee_min_direction_dot={bossMinimumDirectionDot:0.###}");
            GetTree().Quit(0);
        }
        catch (Exception exception)
        {
            GetTree().Paused = false;
            GD.PushError($"GX_ALIGNMENT_FAIL: {exception.Message}");
            GetTree().Quit(1);
        }
    }

    public void RecordDiagnosticMethodEvent(long authoredToken)
    {
        _diagnosticMethodTokens.Add(authoredToken);
        _diagnosticMethodPhysicsFrames.Add(Engine.GetPhysicsFrames());
    }

    private async Task RunAttackActionDiagnostic()
    {
        var controller = GetNode<RunController>("../RunController");
        var encounter = GetNode<EncounterController>("../EncounterController");
        var player = GetNode<PlayerController>("../Player");
        var animationTree = GetNode<PlayerAnimationTree>(
            "../Player/VisualRoot/AnimationTree");
        var weaponBase = GetNode<BoneAttachment3D>(
            "../Player/VisualRoot/WeaponBaseSocket");
        var weaponTip = GetNode<BoneAttachment3D>(
            "../Player/VisualRoot/WeaponTipSocket");
        var whirlingBase = GetNode<BoneAttachment3D>(
            "../Player/VisualRoot/WhirlingBaseSocket");
        var whirlingTip = GetNode<BoneAttachment3D>(
            "../Player/VisualRoot/WhirlingTipSocket");

        encounter.ProcessMode = ProcessModeEnum.Disabled;
        animationTree.CallbackModeProcess =
            AnimationMixer.AnimationCallbackModeProcess.Physics;
        Require(
            animationTree.CallbackModeProcess ==
            AnimationMixer.AnimationCallbackModeProcess.Physics,
            "Player AnimationTree did not accept physics callback processing.");

        Require(
            weaponBase.UseExternalSkeleton &&
            weaponBase.BoneName == "WeaponBase",
            "Diagnostic primary blade base did not bind to WeaponBase.");
        Require(
            weaponTip.UseExternalSkeleton &&
            weaponTip.BoneName == "WeaponTip",
            "Diagnostic primary blade tip did not bind to WeaponTip.");
        Require(
            whirlingBase.BoneName == "WhirlingBladeBase" &&
            whirlingTip.BoneName == "WhirlingBladeTip" &&
            whirlingBase.UseExternalSkeleton && whirlingTip.UseExternalSkeleton,
            "Diagnostic Whirling blade pair did not bind to its dedicated bones.");

        controller.RequestStart();
        await WaitFor(
            () => controller.CurrentPhase == RunPhase.ActI,
            10,
            "Attack diagnostic did not enter ACT I.");

        var baseSlash = await SamplePrimaryTrajectory(
            player,
            weaponBase,
            weaponTip,
            MutationId.None,
            stopAtWhirlingSecondPass: false);
        var piercing = await SamplePrimaryTrajectory(
            player,
            weaponBase,
            weaponTip,
            MutationId.Piercing,
            stopAtWhirlingSecondPass: false);
        var (whirlingFirst, whirlingSecond) = await SampleWhirlingTrajectories(
            player,
            weaponBase,
            weaponTip,
            whirlingBase,
            whirlingTip);

        var piercingDefinition = Array.Find(
            MutationCatalog.LoadOrdered(),
            definition => definition.Id == MutationId.Piercing)
            ?? throw new InvalidOperationException(
                "Piercing definition was unavailable to the attack diagnostic.");
        // Piercing is an authored thrust, so it is deliberately exempt from the
        // sweep floor; every other converted path is a swing and must arc.
        ValidateTrajectory("base", baseSlash, player.AttackRange, MinimumSlashArcDegrees);
        ValidateTrajectory("piercing", piercing, piercingDefinition.BoxLength, 0.0f);
        ValidateTrajectory("whirling_first", whirlingFirst, player.AttackRange, MinimumSlashArcDegrees);
        ValidateTrajectory("whirling_second", whirlingSecond, player.AttackRange, MinimumWhirlArcDegrees);

        await VerifyMethodTrackPlaybackIdentityLimitation();

        GD.Print(
            "T1_ATTACK_DIAGNOSTIC_PASS " +
            FormatTrajectory("base", baseSlash) + " " +
            FormatTrajectory("piercing", piercing) + " " +
            FormatTrajectory("whirling_first", whirlingFirst) + " " +
            FormatTrajectory("whirling_second", whirlingSecond) + " " +
            $"callback_mode=physics method_delivery_calls={_diagnosticMethodTokens.Count} " +
            $"playback_starts={_diagnosticPlaybackStarts} " +
            "boundary_source=physics_position_polling " +
            "method_track_identity=static_token_rejected");

    }

    private async Task<TrajectoryMetrics> SamplePrimaryTrajectory(
        PlayerController player,
        Node3D bladeBase,
        Node3D bladeTip,
        MutationId mutation,
        bool stopAtWhirlingSecondPass)
    {
        await WaitFor(
            () => player.State == PlayerController.PlayerState.Move,
            90,
            $"Player did not recover before {mutation} trajectory sampling.");
        player.SetMutation(mutation);
        var initialWhirlingCount = player.WhirlSecondPassCount;
        Require(
            player.BeginAttackForDirection(Vector3.Right),
            $"Could not begin {mutation} trajectory sampling.");

        var metrics = new TrajectoryMetrics();
        for (var frame = 0; frame < 60; frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            if (stopAtWhirlingSecondPass &&
                player.WhirlSecondPassCount > initialWhirlingCount)
            {
                break;
            }

            metrics.Sample(player.GlobalPosition, bladeBase.GlobalPosition, bladeTip.GlobalPosition);
            if (!stopAtWhirlingSecondPass &&
                metrics.SampleCount > 1 &&
                player.State == PlayerController.PlayerState.Move)
            {
                break;
            }
        }

        return metrics;
    }

    private async Task<(TrajectoryMetrics First, TrajectoryMetrics Second)>
        SampleWhirlingTrajectories(
            PlayerController player,
            Node3D primaryBladeBase,
            Node3D primaryBladeTip,
            Node3D secondaryBladeBase,
            Node3D secondaryBladeTip)
    {
        await WaitFor(
            () => player.State == PlayerController.PlayerState.Move,
            90,
            "Player did not recover before Whirling trajectory sampling.");
        player.SetMutation(MutationId.WhirlingBlade);
        var whirlingAttachment = GetNode<BoneAttachment3D>(
            "../Player/VisualRoot/MutationParts/WhirlingBlade");
        var secondaryBlade = whirlingAttachment.FindChild(
            "SecondaryCeramicBlade",
            true,
            false) as MeshInstance3D;
        Require(secondaryBlade?.Mesh is not null,
            "Whirling diagnostic could not resolve SecondaryCeramicBlade geometry.");

        var initialWhirlingCount = player.WhirlSecondPassCount;
        Require(player.BeginAttackForDirection(Vector3.Right),
            "Could not begin Whirling trajectory sampling.");

        var first = new TrajectoryMetrics();
        for (var frame = 0; frame < 90; frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            if (player.WhirlSecondPassCount > initialWhirlingCount)
            {
                break;
            }
            first.Sample(
                player.GlobalPosition,
                primaryBladeBase.GlobalPosition,
                primaryBladeTip.GlobalPosition);
        }
        Require(player.WhirlSecondPassCount > initialWhirlingCount,
            "Whirling second pass did not start during trajectory sampling.");

        var second = new TrajectoryMetrics();
        var maximumVisibleTipError = 0.0f;
        var maximumErrorBladeBase = Vector3.Zero;
        var maximumErrorSocketTip = Vector3.Zero;
        var maximumErrorVisibleTip = Vector3.Zero;
        for (var frame = 0; frame < 30; frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            secondaryBladeBase.ForceUpdateTransform();
            secondaryBladeTip.ForceUpdateTransform();
            var visibleTipPosition = ResolveFarthestAabbEndpoint(
                secondaryBlade!,
                secondaryBladeBase.GlobalPosition);
            var visibleTipError =
                secondaryBladeTip.GlobalPosition.DistanceTo(visibleTipPosition);
            if (visibleTipError > maximumVisibleTipError)
            {
                maximumVisibleTipError = visibleTipError;
                maximumErrorBladeBase = secondaryBladeBase.GlobalPosition;
                maximumErrorSocketTip = secondaryBladeTip.GlobalPosition;
                maximumErrorVisibleTip = visibleTipPosition;
            }
            second.Sample(
                player.GlobalPosition,
                secondaryBladeBase.GlobalPosition,
                secondaryBladeTip.GlobalPosition);
        }
        Require(
            maximumVisibleTipError <= MaximumAlignmentErrorMeters,
            $"WhirlingTipSocket missed the visible secondary blade endpoint " +
            $"(maximum_error={maximumVisibleTipError:0.###} m, " +
            $"blade_base={maximumErrorBladeBase}, " +
            $"socket_tip={maximumErrorSocketTip}, " +
            $"visible_tip={maximumErrorVisibleTip}, " +
            $"required_error<={MaximumAlignmentErrorMeters:0.###} m).");

        return (first, second);
    }

    private async Task VerifyMethodTrackPlaybackIdentityLimitation()
    {
        const long authoredToken = 101;
        var probe = new AnimationPlayer
        {
            Name = "AttackMethodTrackProbe",
            RootNode = new NodePath(".."),
            CallbackModeProcess = AnimationMixer.AnimationCallbackModeProcess.Physics,
            CallbackModeMethod = AnimationMixer.AnimationCallbackModeMethod.Immediate,
        };
        AddChild(probe);
        probe.AnimationStarted += _ => _diagnosticPlaybackStarts++;

        var animation = new Animation
        {
            Length = 0.08f,
            LoopMode = Animation.LoopModeEnum.None,
        };
        var methodTrack = animation.AddTrack(Animation.TrackType.Method);
        animation.TrackSetPath(methodTrack, new NodePath("."));
        animation.TrackInsertKey(
            methodTrack,
            0.04f,
            new Godot.Collections.Dictionary
            {
                ["method"] = new StringName(nameof(RecordDiagnosticMethodEvent)),
                ["args"] = new Godot.Collections.Array { authoredToken },
            });
        var library = new AnimationLibrary();
        library.AddAnimation("identity_probe", animation);
        probe.AddAnimationLibrary(string.Empty, library);

        probe.Play("identity_probe");
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        probe.Stop();
        probe.Play("identity_probe");
        await WaitFor(
            () => _diagnosticMethodTokens.Count == 1,
            10,
            "Physics method track did not deliver after interrupted replay.");
        probe.Stop();
        probe.Play("identity_probe");
        await WaitFor(
            () => _diagnosticMethodTokens.Count == 2,
            10,
            "Physics method track did not deliver after same-clip replay.");

        Require(_diagnosticPlaybackStarts == 3,
            "AnimationStarted did not report every probe playback.");
        Require(
            _diagnosticMethodTokens.Count == 2 &&
            _diagnosticMethodTokens[0] == authoredToken &&
            _diagnosticMethodTokens[1] == authoredToken,
            "Method-track parameters were not static across playbacks as expected.");
        Require(
            _diagnosticMethodPhysicsFrames[0] > 0 &&
            _diagnosticMethodPhysicsFrames[1] >= _diagnosticMethodPhysicsFrames[0],
            "Method-track callbacks were not observed on physics frames.");

        probe.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
    }

    private static Vector3 ResolveFarthestAabbEndpoint(
        MeshInstance3D mesh,
        Vector3 basePosition)
    {
        var aabb = mesh.GetAabb();
        var center = aabb.GetCenter();
        var size = aabb.Size;
        var halfLength = Mathf.Max(size.X, Mathf.Max(size.Y, size.Z)) * 0.5f;
        Vector3 axis;
        if (size.X >= size.Y && size.X >= size.Z)
        {
            axis = Vector3.Right;
        }
        else if (size.Y >= size.Z)
        {
            axis = Vector3.Up;
        }
        else
        {
            axis = Vector3.Back;
        }

        var first = mesh.ToGlobal(center - (axis * halfLength));
        var second = mesh.ToGlobal(center + (axis * halfLength));
        return first.DistanceSquaredTo(basePosition) >= second.DistanceSquaredTo(basePosition)
            ? first
            : second;
    }

    private static void ValidateTrajectory(
        string label,
        TrajectoryMetrics metrics,
        float expectedReach,
        float minimumArcDegrees)
    {
        Require(metrics.SampleCount >= 5,
            $"{label} trajectory produced too few samples ({metrics.SampleCount}).");
        Require(metrics.MaximumPlanarReach >= expectedReach - MaximumAlignmentErrorMeters,
            $"{label} visible reach was short " +
            $"({metrics.MaximumPlanarReach:0.###} m < " +
            $"{expectedReach - MaximumAlignmentErrorMeters:0.###} m).");
        Require(metrics.CumulativeTipTravel >= MinimumVisibleTipTravelMeters,
            $"{label} trajectory was effectively static " +
            $"({metrics.CumulativeTipTravel:0.###} m < " +
            $"{MinimumVisibleTipTravelMeters:0.###} m).");
        // Reach and tip travel alone cannot tell a slash from a thrust: a two
        // metre blade poked straight forward satisfies both. Swinging paths
        // must also prove they actually sweep.
        Require(metrics.MaximumPlanarArcDegrees >= minimumArcDegrees,
            $"{label} did not sweep: planar arc was " +
            $"{metrics.MaximumPlanarArcDegrees:0.###} deg, below the " +
            $"{minimumArcDegrees:0.###} deg minimum for a swinging attack. " +
            "Reach and tip travel can be satisfied by a forward thrust alone.");
    }

    private static string FormatTrajectory(string label, TrajectoryMetrics metrics)
    {
        return $"{label}_samples={metrics.SampleCount} " +
            $"{label}_reach_m={metrics.MaximumPlanarReach:0.###} " +
            $"{label}_tip_travel_m={metrics.CumulativeTipTravel:0.###} " +
            $"{label}_arc_deg={metrics.MaximumPlanarArcDegrees:0.###} " +
            $"{label}_blade_length_m={metrics.MaximumBladeLength:0.###}";
    }

    private sealed class TrajectoryMetrics
    {
        private readonly List<Vector3> _planarDirections = [];
        private Vector3 _previousTip;
        private bool _hasPreviousTip;

        public int SampleCount { get; private set; }
        public float MaximumPlanarReach { get; private set; }
        public float CumulativeTipTravel { get; private set; }
        public float MaximumPlanarArcDegrees { get; private set; }
        public float MaximumBladeLength { get; private set; }

        public void Sample(Vector3 origin, Vector3 bladeBase, Vector3 bladeTip)
        {
            SampleCount++;
            var planarOffset = bladeTip - origin;
            planarOffset.Y = 0.0f;
            MaximumPlanarReach = Mathf.Max(MaximumPlanarReach, planarOffset.Length());
            MaximumBladeLength = Mathf.Max(
                MaximumBladeLength,
                bladeBase.DistanceTo(bladeTip));

            if (_hasPreviousTip)
            {
                CumulativeTipTravel += _previousTip.DistanceTo(bladeTip);
            }
            _previousTip = bladeTip;
            _hasPreviousTip = true;

            if (planarOffset.LengthSquared() <= 0.0001f)
            {
                return;
            }
            var direction = planarOffset.Normalized();
            foreach (var previousDirection in _planarDirections)
            {
                var angle = Mathf.RadToDeg(Mathf.Acos(Mathf.Clamp(
                    previousDirection.Dot(direction),
                    -1.0f,
                    1.0f)));
                MaximumPlanarArcDegrees = Mathf.Max(MaximumPlanarArcDegrees, angle);
            }
            _planarDirections.Add(direction);
        }
    }

    /// <summary>
    /// Independently verifies that one converted player attack path damages a
    /// target sitting inside its visible swept blade volume, and does not
    /// damage controls outside it.
    ///
    /// This replaces the obsolete "weapon tip sits at exactly AttackRange"
    /// invariant, which described the old static hitbox rather than the
    /// animated blade. The probe pass records where the blade actually
    /// travels during the damage window; the assert pass then places an
    /// intended target on that recorded path plus two controls (one beyond
    /// reach, one directly overhead) and requires collision to agree with
    /// the observed visual geometry.
    /// </summary>
    private async Task<BladeOverlapResult> SamplePlayerBladeOverlap(
        string label,
        MutationId mutation,
        bool secondPass)
    {
        var player = GetNode<PlayerController>("../Player");
        var hitbox = player.GetNode<Hitbox3D>("AttackHitbox");
        var socketRoot = secondPass ? "Whirling" : "Weapon";
        var bladeBase = GetNode<BoneAttachment3D>(
            $"../Player/VisualRoot/{socketRoot}BaseSocket");
        var bladeTip = GetNode<BoneAttachment3D>(
            $"../Player/VisualRoot/{socketRoot}TipSocket");

        var probe = await ProbeBladeWindow(player, hitbox, bladeBase, bladeTip, mutation, secondPass);
        Require(probe.Count >= 3,
            $"{label} produced too few blade-window samples to place a target ({probe.Count}).");

        // Track the farthest-reaching tip sample. That point is the strongest
        // discriminator against the retired static hitbox: for the base slash
        // it sits at ~2.89 m, outside the old AttackRange circle, so a
        // regression back to static collision fails here rather than passing
        // quietly.
        var maximumPlanarReach = 0.0f;
        var reachOffset = Vector3.Zero;
        foreach (var sample in probe)
        {
            var offset = sample.Tip - sample.Origin;
            offset.Y = 0.0f;
            if (offset.Length() > maximumPlanarReach)
            {
                maximumPlanarReach = offset.Length();
                reachOffset = sample.Tip - sample.Origin;
            }
        }

        // Anchor the mid-blade target to the blade's midpoint at the middle of
        // the recorded window, stored relative to the player so the assert
        // pass stays correct even if the player shifted between passes. Its
        // job is proving the sweep covers the whole blade, not only the tip.
        var middle = probe[probe.Count / 2];
        var intendedOffset = ((middle.Base + middle.Tip) * 0.5f) - middle.Origin;

        var intended = CreateOverlapTarget();
        var reachTarget = CreateOverlapTarget();
        var farControl = CreateOverlapTarget();
        var highControl = CreateOverlapTarget();
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);

        await WaitFor(
            () => player.State == PlayerController.PlayerState.Move,
            120,
            $"{label} did not recover before its blade-overlap assert pass.");
        var playerOrigin = player.GlobalPosition;
        intended.Target.GlobalPosition = playerOrigin + intendedOffset;
        reachTarget.Target.GlobalPosition = playerOrigin + reachOffset;
        farControl.Target.GlobalPosition = playerOrigin + (Vector3.Right * 8.0f);
        highControl.Target.GlobalPosition = playerOrigin + intendedOffset + (Vector3.Up * 5.0f);

        player.SetMutation(mutation);
        var initialSecondPassCount = player.WhirlSecondPassCount;
        Require(player.BeginAttackForDirection(Vector3.Right),
            $"{label} could not begin its blade-overlap assert pass.");

        var deadlineFrames = secondPass ? 150 : 120;
        for (var frame = 0; frame < deadlineFrames; frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            var windowReached = !secondPass || player.WhirlSecondPassCount > initialSecondPassCount;
            if (windowReached &&
                intended.Health.CurrentHealth < intended.Health.MaxHealth &&
                reachTarget.Health.CurrentHealth < reachTarget.Health.MaxHealth)
            {
                break;
            }
        }

        var intendedHit = intended.Health.CurrentHealth < intended.Health.MaxHealth;
        var reachHit = reachTarget.Health.CurrentHealth < reachTarget.Health.MaxHealth;
        var farExcluded = Mathf.IsEqualApprox(
            farControl.Health.CurrentHealth, farControl.Health.MaxHealth);
        var highExcluded = Mathf.IsEqualApprox(
            highControl.Health.CurrentHealth, highControl.Health.MaxHealth);

        Require(intendedHit,
            $"{label} did not damage a target placed mid-blade inside its own visible swept " +
            $"volume (offset={intendedOffset}, window_samples={probe.Count}, " +
            $"reach={maximumPlanarReach:0.###} m).");
        Require(reachHit,
            $"{label} did not damage a target at its own farthest observed blade tip " +
            $"(offset={reachOffset}, reach={maximumPlanarReach:0.###} m).");
        Require(farExcluded,
            $"{label} damaged a control target 8 m away, far beyond its " +
            $"{maximumPlanarReach:0.###} m observed reach.");
        Require(highExcluded,
            $"{label} damaged a control target 5 m directly overhead; the swept volume " +
            "is not bounded vertically.");

        intended.Target.QueueFree();
        reachTarget.Target.QueueFree();
        farControl.Target.QueueFree();
        highControl.Target.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);

        return new BladeOverlapResult(
            label, probe.Count, maximumPlanarReach, intendedHit, reachHit, farExcluded, highExcluded);
    }

    /// <summary>
    /// Runs one attack with no targets present and records the blade segment
    /// on every physics frame the hitbox is armed, so the assert pass can
    /// place targets against real observed geometry.
    /// </summary>
    private async Task<List<(Vector3 Origin, Vector3 Base, Vector3 Tip)>> ProbeBladeWindow(
        PlayerController player,
        Hitbox3D hitbox,
        Node3D bladeBase,
        Node3D bladeTip,
        MutationId mutation,
        bool secondPass)
    {
        await WaitFor(
            () => player.State == PlayerController.PlayerState.Move,
            120,
            $"Player did not recover before probing {mutation} blade geometry.");
        player.SetMutation(mutation);
        var initialSecondPassCount = player.WhirlSecondPassCount;
        Require(player.BeginAttackForDirection(Vector3.Right),
            $"Could not begin the {mutation} blade-geometry probe.");

        var samples = new List<(Vector3 Origin, Vector3 Base, Vector3 Tip)>();
        var deadlineFrames = secondPass ? 150 : 120;
        for (var frame = 0; frame < deadlineFrames; frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            var inWindow = hitbox.IsActive &&
                (!secondPass || player.WhirlSecondPassCount > initialSecondPassCount);
            if (inWindow)
            {
                bladeBase.ForceUpdateTransform();
                bladeTip.ForceUpdateTransform();
                samples.Add((
                    player.GlobalPosition,
                    bladeBase.GlobalPosition,
                    bladeTip.GlobalPosition));
            }
            else if (samples.Count > 0)
            {
                break;
            }
        }

        return samples;
    }

    private (Node3D Target, HealthComponent Health) CreateOverlapTarget()
    {
        var target = new Node3D();
        var health = new HealthComponent { Name = "Health", MaxHealth = 500.0f };
        var hurtbox = new Hurtbox3D
        {
            Name = "Hurtbox",
            Faction = Faction.Enemy,
            Monitoring = false,
            CollisionLayer = 64,
            CollisionMask = 0,
        };
        hurtbox.AddChild(new CollisionShape3D { Shape = new SphereShape3D { Radius = 0.25f } });
        target.AddChild(health);
        target.AddChild(hurtbox);
        GetNode<Node3D>("../EnemyContainer").AddChild(target);
        return (target, health);
    }

    private static string FormatBladeOverlap(BladeOverlapResult result)
    {
        return $"{result.Label}_window_samples={result.WindowSamples} " +
            $"{result.Label}_reach_m={result.MaximumPlanarReach:0.###} " +
            $"{result.Label}_midblade_overlap={(result.IntendedHit ? 1 : 0)} " +
            $"{result.Label}_reach_overlap={(result.ReachHit ? 1 : 0)} " +
            $"{result.Label}_far_control_excluded={(result.FarControlExcluded ? 1 : 0)} " +
            $"{result.Label}_high_control_excluded={(result.HighControlExcluded ? 1 : 0)}";
    }

    private sealed record BladeOverlapResult(
        string Label,
        int WindowSamples,
        float MaximumPlanarReach,
        bool IntendedHit,
        bool ReachHit,
        bool FarControlExcluded,
        bool HighControlExcluded);

    private async Task<(int Samples, float MaximumError, float MinimumDirectionDot)>
        SampleBossMeleeAttack()
    {
        var enemyContainer = GetNode<Node3D>("../EnemyContainer");
        var boss = GD.Load<PackedScene>("res://scenes/enemies/MiniBoss.tscn")
            .Instantiate<MiniBoss>();
        enemyContainer.AddChild(boss);
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);

        var weaponTip = boss.GetNode<BoneAttachment3D>("VisualRoot/WeaponTipSocket");
        var hitbox = boss.GetNode<Hitbox3D>("AttackHitbox");
        Require(
            weaponTip.BoneName == "WeaponTip" && weaponTip.UseExternalSkeleton,
            "Boss WeaponTipSocket is not bound through the stable external skeleton contract.");

        var direction = Vector3.Right;
        const float halfAngle = 65.0f;
        boss.BeginMeleeAttackForDirectionForTest(direction);

        var samples = 0;
        var maximumError = 0.0f;
        var minimumObservedDirectionDot = 1.0f;
        var minimumAllowedDirectionDot = Mathf.Cos(
            Mathf.DegToRad(halfAngle + AngularToleranceDegrees));
        for (var frame = 0; frame < 30; frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            if (hitbox.IsActive)
            {
                var tipOffset = weaponTip.GlobalPosition - boss.GlobalPosition;
                tipOffset.Y = 0.0f;
                var radius = tipOffset.Length();
                maximumError = Mathf.Max(
                    maximumError,
                    Mathf.Abs(radius - boss.MeleeRange));
                samples++;
                var directionDot = radius > 0.0001f
                    ? tipOffset.Normalized().Dot(direction)
                    : -1.0f;
                minimumObservedDirectionDot = Mathf.Min(minimumObservedDirectionDot, directionDot);
            }

            if (samples > 0 && !hitbox.IsActive)
            {
                break;
            }
        }

        Require(samples > 0, "Boss melee attack produced no active-interval alignment samples.");
        Require(
            maximumError <= MaximumAlignmentErrorMeters &&
            minimumObservedDirectionDot >= minimumAllowedDirectionDot,
            $"Boss weapon tip missed the melee hitbox edge/sector " +
            $"(maximum_radial_error={maximumError:0.###} m, " +
            $"minimum_direction_dot={minimumObservedDirectionDot:0.###}, " +
            $"required_error<={MaximumAlignmentErrorMeters:0.###}, " +
            $"required_dot>={minimumAllowedDirectionDot:0.###}).");
        boss.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        return (samples, maximumError, minimumObservedDirectionDot);
    }

    private async Task<(int Samples, float MaximumError, float MinimumDirectionDot)>
        SampleChaserAttack(bool teachingSweep)
    {
        var encounter = GetNode<EncounterController>("../EncounterController");
        encounter.ProcessMode = ProcessModeEnum.Disabled;
        var enemyContainer = GetNode<Node3D>("../EnemyContainer");
        foreach (var child in enemyContainer.GetChildren())
        {
            if (child is EnemyBase)
            {
                child.QueueFree();
            }
        }
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);

        var chaser = GD.Load<PackedScene>("res://scenes/enemies/ChaserEnemy.tscn")
            .Instantiate<ChaserEnemy>();
        enemyContainer.AddChild(chaser);
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);

        var weaponTip = chaser.GetNode<BoneAttachment3D>("VisualRoot/WeaponTipSocket");
        var hitbox = chaser.GetNode<Hitbox3D>("AttackHitbox");
        Require(
            weaponTip.BoneName == "WeaponTip" && weaponTip.UseExternalSkeleton,
            "Chaser WeaponTipSocket is not bound through the stable external skeleton contract.");

        var direction = Vector3.Right;
        var range = teachingSweep ? 3.2f : 1.9f;
        var halfAngle = teachingSweep ? 105.0f : 60.0f;
        chaser.BeginAttackForDirectionForTest(direction, teachingSweep);

        var samples = 0;
        var maximumError = 0.0f;
        var minimumObservedDirectionDot = 1.0f;
        var minimumAllowedDirectionDot = Mathf.Cos(
            Mathf.DegToRad(halfAngle + AngularToleranceDegrees));
        for (var frame = 0; frame < 30; frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            if (hitbox.IsActive)
            {
                var tipOffset = weaponTip.GlobalPosition - chaser.GlobalPosition;
                tipOffset.Y = 0.0f;
                var radius = tipOffset.Length();
                maximumError = Mathf.Max(maximumError, Mathf.Abs(radius - range));
                samples++;

                var directionDot = radius > 0.0001f
                    ? tipOffset.Normalized().Dot(direction)
                    : -1.0f;
                minimumObservedDirectionDot = Mathf.Min(minimumObservedDirectionDot, directionDot);
            }

            if (samples > 0 && !hitbox.IsActive)
            {
                break;
            }
        }

        var attackName = teachingSweep ? "teaching sweep" : "base attack";
        Require(samples > 0, $"Chaser {attackName} produced no active-interval alignment samples.");
        Require(
            maximumError <= MaximumAlignmentErrorMeters &&
            minimumObservedDirectionDot >= minimumAllowedDirectionDot,
            $"Chaser weapon tip missed the {attackName} hitbox edge/sector " +
            $"(maximum_radial_error={maximumError:0.###} m, " +
            $"minimum_direction_dot={minimumObservedDirectionDot:0.###}, " +
            $"required_error<={MaximumAlignmentErrorMeters:0.###}, " +
            $"required_dot>={minimumAllowedDirectionDot:0.###}).");
        chaser.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        return (samples, maximumError, minimumObservedDirectionDot);
    }

    private async Task WaitFor(Func<bool> predicate, int deadlineFrames, string failureMessage)
    {
        for (var frame = 0; frame < deadlineFrames; frame++)
        {
            if (predicate())
            {
                return;
            }
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }
        Require(predicate(), failureMessage);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}
