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

            var (playerSamples, playerMaximumError, playerMinimumDirectionDot) =
                await SamplePlayerBaseAttack();
            var (piercingSamples, piercingMaximumError, piercingMinimumDirectionDot) =
                await SamplePlayerPiercingAttack();
            var (whirlingSamples, whirlingMaximumError, whirlingMinimumDirectionDot) =
                await SamplePlayerWhirlingSecondPass();
            var (chaserBaseSamples, chaserBaseMaximumError, chaserBaseMinimumDirectionDot) =
                await SampleChaserAttack(false);
            var (chaserSweepSamples, chaserSweepMaximumError, chaserSweepMinimumDirectionDot) =
                await SampleChaserAttack(true);
            var (bossSamples, bossMaximumError, bossMinimumDirectionDot) =
                await SampleBossMeleeAttack();
            GD.Print(
                $"GX_ALIGNMENT_PASS player_base_samples={playerSamples} " +
                $"player_base_max_error_m={playerMaximumError:0.###} " +
                $"player_base_min_direction_dot={playerMinimumDirectionDot:0.###} " +
                $"player_piercing_samples={piercingSamples} " +
                $"player_piercing_max_error_m={piercingMaximumError:0.###} " +
                $"player_piercing_min_direction_dot={piercingMinimumDirectionDot:0.###} " +
                $"player_whirling_second_samples={whirlingSamples} " +
                $"player_whirling_second_max_error_m={whirlingMaximumError:0.###} " +
                $"player_whirling_second_min_direction_dot={whirlingMinimumDirectionDot:0.###} " +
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
        ValidateTrajectory("base", baseSlash, player.AttackRange);
        ValidateTrajectory("piercing", piercing, piercingDefinition.BoxLength);
        ValidateTrajectory("whirling_first", whirlingFirst, player.AttackRange);
        ValidateTrajectory("whirling_second", whirlingSecond, player.AttackRange);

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
        float expectedReach)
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

    private async Task<(int Samples, float MaximumError, float MinimumDirectionDot)> SamplePlayerBaseAttack()
    {
        var controller = GetNode<RunController>("../RunController");
        var player = GetNode<PlayerController>("../Player");
        var weaponTip = GetNode<BoneAttachment3D>("../Player/VisualRoot/WeaponTipSocket");
        Require(
            weaponTip.BoneName == "WeaponTip" && weaponTip.UseExternalSkeleton,
            "Player WeaponTipSocket is not bound through the stable external skeleton contract.");

        controller.RequestStart();
        await WaitFor(
            () => controller.CurrentPhase == RunPhase.ActI,
            10,
            "Alignment smoke did not enter ACT I.");

        var direction = Vector3.Right;
        Require(player.BeginAttackForDirection(direction), "Player base attack could not begin.");

        var samples = 0;
        var maximumError = 0.0f;
        var minimumObservedDirectionDot = 1.0f;
        var minimumAllowedDirectionDot = Mathf.Cos(
            Mathf.DegToRad(player.AttackHalfAngleDegrees + AngularToleranceDegrees));
        for (var frame = 0; frame < 60; frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            if (player.State == PlayerController.PlayerState.AttackActive)
            {
                var tipOffset = weaponTip.GlobalPosition - player.GlobalPosition;
                tipOffset.Y = 0.0f;
                var radius = tipOffset.Length();
                var error = Mathf.Abs(radius - player.AttackRange);
                maximumError = Mathf.Max(maximumError, error);
                samples++;

                var directionDot = radius > 0.0001f
                    ? tipOffset.Normalized().Dot(direction)
                    : -1.0f;
                minimumObservedDirectionDot = Mathf.Min(minimumObservedDirectionDot, directionDot);
            }

            if (samples > 0 && player.State == PlayerController.PlayerState.Move)
            {
                break;
            }
        }

        Require(samples > 0, "Player base attack produced no active-interval alignment samples.");
        Require(
            maximumError <= MaximumAlignmentErrorMeters &&
            minimumObservedDirectionDot >= minimumAllowedDirectionDot,
            $"Player weapon tip missed the base hitbox edge/sector " +
            $"(maximum_radial_error={maximumError:0.###} m, " +
            $"minimum_direction_dot={minimumObservedDirectionDot:0.###}, " +
            $"required_error<={MaximumAlignmentErrorMeters:0.###}, " +
            $"required_dot>={minimumAllowedDirectionDot:0.###}).");
        return (samples, maximumError, minimumObservedDirectionDot);
    }

    private async Task<(int Samples, float MaximumError, float MinimumDirectionDot)>
        SamplePlayerPiercingAttack()
    {
        var player = GetNode<PlayerController>("../Player");
        var weaponTip = GetNode<BoneAttachment3D>("../Player/VisualRoot/WeaponTipSocket");
        var piercing = Array.Find(
            MutationCatalog.LoadOrdered(),
            mutation => mutation.Id == MutationId.Piercing)
            ?? throw new InvalidOperationException(
                "Piercing definition was unavailable to alignment smoke.");
        player.SetMutation(MutationId.Piercing);

        var direction = Vector3.Right;
        Require(player.BeginAttackForDirection(direction), "Player Piercing attack could not begin.");

        var samples = 0;
        var maximumError = 0.0f;
        var minimumObservedDirectionDot = 1.0f;
        var minimumAllowedDirectionDot = Mathf.Cos(Mathf.DegToRad(AngularToleranceDegrees));
        for (var frame = 0; frame < 60; frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            if (player.State == PlayerController.PlayerState.AttackActive)
            {
                var tipOffset = weaponTip.GlobalPosition - player.GlobalPosition;
                tipOffset.Y = 0.0f;
                var radius = tipOffset.Length();
                maximumError = Mathf.Max(maximumError, Mathf.Abs(radius - piercing.BoxLength));
                samples++;
                var directionDot = radius > 0.0001f
                    ? tipOffset.Normalized().Dot(direction)
                    : -1.0f;
                minimumObservedDirectionDot = Mathf.Min(minimumObservedDirectionDot, directionDot);
            }

            if (samples > 0 && player.State == PlayerController.PlayerState.Move)
            {
                break;
            }
        }

        Require(samples > 0, "Player Piercing attack produced no active-interval alignment samples.");
        Require(
            maximumError <= MaximumAlignmentErrorMeters &&
            minimumObservedDirectionDot >= minimumAllowedDirectionDot,
            $"Player weapon tip missed the Piercing box edge/axis " +
            $"(maximum_radial_error={maximumError:0.###} m, " +
            $"minimum_direction_dot={minimumObservedDirectionDot:0.###}, " +
            $"required_error<={MaximumAlignmentErrorMeters:0.###}, " +
            $"required_dot>={minimumAllowedDirectionDot:0.###}).");
        return (samples, maximumError, minimumObservedDirectionDot);
    }

    private async Task<(int Samples, float MaximumError, float MinimumDirectionDot)>
        SamplePlayerWhirlingSecondPass()
    {
        var player = GetNode<PlayerController>("../Player");
        var weaponBase = GetNode<BoneAttachment3D>(
            "../Player/VisualRoot/WhirlingBaseSocket");
        var weaponTip = GetNode<BoneAttachment3D>(
            "../Player/VisualRoot/WhirlingTipSocket");
        var secondaryBlade = GetNode<BoneAttachment3D>(
            "../Player/VisualRoot/MutationParts/WhirlingBlade").FindChild(
                "SecondaryCeramicBlade",
                true,
                false) as MeshInstance3D;
        var hitbox = player.GetNode<Hitbox3D>("AttackHitbox");
        Require(
            weaponBase.BoneName == "WhirlingBladeBase" &&
            weaponTip.BoneName == "WhirlingBladeTip" &&
            weaponBase.UseExternalSkeleton && weaponTip.UseExternalSkeleton,
            "Player Whirling blade socket pair is not bound to its dedicated bones.");
        Require(secondaryBlade?.Mesh is not null,
            "Player Whirling Blade alignment could not resolve visible geometry.");
        player.SetMutation(MutationId.WhirlingBlade);

        var initialSecondPassCount = player.WhirlSecondPassCount;
        Require(player.BeginAttackForDirection(Vector3.Right),
            "Player Whirling Blade attack could not begin.");

        var samples = 0;
        var maximumError = 0.0f;
        var minimumObservedDirectionDot = 1.0f;
        var minimumAllowedDirectionDot = Mathf.Cos(Mathf.DegToRad(AngularToleranceDegrees));
        for (var frame = 0; frame < 90; frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            var secondPassStarted = player.WhirlSecondPassCount > initialSecondPassCount;
            if (secondPassStarted && hitbox.IsActive)
            {
                var visibleTip = ResolveFarthestAabbEndpoint(
                    secondaryBlade!,
                    weaponBase.GlobalPosition);
                var socketDirection = weaponTip.GlobalPosition - weaponBase.GlobalPosition;
                var visibleDirection = visibleTip - weaponBase.GlobalPosition;
                maximumError = Mathf.Max(maximumError, weaponTip.GlobalPosition.DistanceTo(visibleTip));
                samples++;
                var directionDot = socketDirection.LengthSquared() > 0.0001f &&
                    visibleDirection.LengthSquared() > 0.0001f
                    ? socketDirection.Normalized().Dot(visibleDirection.Normalized())
                    : -1.0f;
                minimumObservedDirectionDot = Mathf.Min(minimumObservedDirectionDot, directionDot);
            }

            if (samples > 0 && !hitbox.IsActive)
            {
                break;
            }
        }

        Require(samples > 0,
            "Player Whirling Blade second pass produced no active-interval alignment samples.");
        Require(
            maximumError <= MaximumAlignmentErrorMeters &&
            minimumObservedDirectionDot >= minimumAllowedDirectionDot,
            $"Player WhirlingTipSocket missed the visible second-pass blade endpoint " +
            $"(maximum_endpoint_error={maximumError:0.###} m, " +
            $"minimum_direction_dot={minimumObservedDirectionDot:0.###}, " +
            $"required_error<={MaximumAlignmentErrorMeters:0.###}, " +
            $"required_dot>={minimumAllowedDirectionDot:0.###}).");
        return (samples, maximumError, minimumObservedDirectionDot);
    }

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
