using System;
using System.Threading.Tasks;
using Godot;
using ShiftingArena.Actors.Player;
using ShiftingArena.Combat;
using ShiftingArena.Encounters;
using ShiftingArena.Enemies;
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

    public override async void _Ready()
    {
        if (!Array.Exists(OS.GetCmdlineUserArgs(), value => value == "--gx-alignment-smoke"))
        {
            return;
        }

        ProcessMode = ProcessModeEnum.Always;
        try
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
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
        var weaponTip = GetNode<BoneAttachment3D>(
            "../Player/VisualRoot/WhirlingTipSocket");
        var hitbox = player.GetNode<Hitbox3D>("AttackHitbox");
        Require(
            weaponTip.BoneName == "WhirlingTip" && weaponTip.UseExternalSkeleton,
            "Player WhirlingTipSocket is not bound to the authored secondary-blade edge.");
        player.SetMutation(MutationId.WhirlingBlade);

        var direction = Vector3.Right;
        var initialSecondPassCount = player.WhirlSecondPassCount;
        Require(player.BeginAttackForDirection(direction),
            "Player Whirling Blade attack could not begin.");

        var samples = 0;
        var maximumError = 0.0f;
        var minimumObservedDirectionDot = 1.0f;
        var minimumAllowedDirectionDot = Mathf.Cos(
            Mathf.DegToRad(player.AttackHalfAngleDegrees + AngularToleranceDegrees));
        for (var frame = 0; frame < 90; frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            var secondPassStarted = player.WhirlSecondPassCount > initialSecondPassCount;
            if (secondPassStarted && hitbox.IsActive)
            {
                var tipOffset = weaponTip.GlobalPosition - player.GlobalPosition;
                tipOffset.Y = 0.0f;
                var radius = tipOffset.Length();
                maximumError = Mathf.Max(
                    maximumError,
                    Mathf.Abs(radius - player.AttackRange));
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

        Require(samples > 0,
            "Player Whirling Blade second pass produced no active-interval alignment samples.");
        Require(
            maximumError <= MaximumAlignmentErrorMeters &&
            minimumObservedDirectionDot >= minimumAllowedDirectionDot,
            $"Player weapon tip missed the Whirling Blade second-pass edge/sector " +
            $"(maximum_radial_error={maximumError:0.###} m, " +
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
