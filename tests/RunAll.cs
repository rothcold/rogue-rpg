using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using ShiftingArena.Actors.Player;
using ShiftingArena.Autoload;
using ShiftingArena.Cameras;
using ShiftingArena.Combat;
using ShiftingArena.Enemies;
using ShiftingArena.Encounters;
using ShiftingArena.Presentation;
using ShiftingArena.Run;
using ShiftingArena.Ui;
using ShiftingArena.Utilities;

namespace ShiftingArena.Tests;

public partial class RunAll : Node
{
    public override void _EnterTree()
    {
        ProcessMode = ProcessModeEnum.Always;
    }

    public override async void _Ready()
    {
        try
        {
            VerifyMovementNormalization();
            VerifyCameraRelativeMovement();
            VerifyStickDeadzone();
            VerifyGroundPlaneAim();
            VerifyRollInvulnerabilityBoundaries();
            VerifyVisualRuntimeMath();
            VerifyRunDecisionPriority();
            VerifyFailureMessages();
            await VerifyDeviceSwitching();
            await VerifyHealthBoundaries();
            await VerifyHitDeduplicationAndFactionRules();
            await VerifyRunFrameBoundaryAndPauseOwnership();
            await VerifyMissingDependencyFailure();
            await VerifyMissingResourceFailure();
            await VerifyPlayerMovement();
            await VerifyCombatSlice();
            await VerifyPlayerDeathFlow();
            await VerifyEncounterAndPracticeFlow();
            await VerifyPiercingBoxHitbox();
            VerifyMutationDefinitionCatalog();
            await VerifyWhirlingBladeAttackSequence();
            await VerifyPiercingAttackSequence();
            await VerifyAftershockTriggerCounts();
            await VerifyMutationSelectionWiresIntoGameplayAndRestartClears();
            await VerifyMutationSelectionUiKeyboardNavigation();
            await VerifyTitleToResultsVictoryLoop();
            await VerifyPlayerDefeatDuringMiniBoss();
            await VerifyVisualStateDriver();
            await VerifyPresentationStructure();
            await VerifyMeleeAttackWindowPlayback();
            await VerifyMeleeSequenceCancellation();
            await VerifyBladeSweep();
            await VerifyHitStopQueueingAndFreeze();
            await VerifyCameraAdvancesDuringFreeze();
            await VerifySameTickHitBatching();
            GD.Print("T7_TESTS_PASS");
            GD.Print("T8_TESTS_PASS");
            GetTree().Quit(0);
        }
        catch (Exception exception)
        {
            GetTree().Paused = false;
            Input.ActionRelease("move_right");
            GD.PushError($"T8_TESTS_FAIL: {exception.Message}");
            GetTree().Quit(1);
        }
    }

    private static void VerifyMovementNormalization()
    {
        var diagonal = InputMath.NormalizeMovement(Vector2.One);
        Require(Mathf.Abs(diagonal.Length() - 1.0f) <= 0.0001f, "Diagonal movement is faster than axial movement.");
        Require(InputMath.NormalizeMovement(new Vector2(0.5f, 0.0f)).IsEqualApprox(new Vector2(0.5f, 0.0f)),
            "Sub-unit movement magnitude was not preserved.");
    }

    private static void VerifyCameraRelativeMovement()
    {
        var cameraBasis = Basis.Identity.Rotated(Vector3.Up, Mathf.DegToRad(45.0f));
        var right = InputMath.CameraRelativeDirection(Vector2.Right, cameraBasis);
        var up = InputMath.CameraRelativeDirection(Vector2.Up, cameraBasis);
        Require(Mathf.Abs(right.Length() - 1.0f) <= 0.0001f, "Camera-relative right is not normalized.");
        Require(Mathf.Abs(up.Length() - 1.0f) <= 0.0001f, "Camera-relative up is not normalized.");
        Require(Mathf.Abs(right.Dot(up)) <= 0.0001f, "Camera-relative axes are not perpendicular.");
    }

    private static void VerifyStickDeadzone()
    {
        Require(!InputMath.IsValidStickInput(new Vector2(0.21f, 0.0f)), "Stick drift crossed the deadzone.");
        Require(InputMath.IsValidStickInput(new Vector2(0.23f, 0.0f)), "Valid stick input was rejected.");
    }

    private static void VerifyGroundPlaneAim()
    {
        Require(InputMath.TryIntersectHorizontalPlane(
            new Vector3(2.0f, 10.0f, 4.0f),
            new Vector3(0.0f, -1.0f, 0.0f),
            1.0f,
            out var point), "Downward camera ray did not reach the player plane.");
        Require(point.IsEqualApprox(new Vector3(2.0f, 1.0f, 4.0f)), "Ground-plane aim point is incorrect.");
        Require(!InputMath.TryIntersectHorizontalPlane(
            Vector3.Zero,
            Vector3.Right,
            1.0f,
            out _), "Parallel camera ray incorrectly reached the player plane.");
    }

    private static void VerifyRollInvulnerabilityBoundaries()
    {
        Require(!PlayerController.IsRollInvulnerableAt(0.059f),
            "Roll became invulnerable before the documented window.");
        Require(PlayerController.IsRollInvulnerableAt(0.06f),
            "Roll was not invulnerable at the opening boundary.");
        Require(PlayerController.IsRollInvulnerableAt(0.30f),
            "Roll was not invulnerable at the closing boundary.");
        Require(!PlayerController.IsRollInvulnerableAt(0.301f),
            "Roll remained invulnerable after the documented window.");
    }

    private static void VerifyVisualRuntimeMath()
    {
        var lockedAttackFacing = PlayerController.ResolveFacingDirectionForState(
            PlayerController.PlayerState.AttackActive,
            Vector3.Left,
            Vector3.Right,
            Vector3.Back);
        Require(lockedAttackFacing.IsEqualApprox(Vector3.Right),
            "Player attack facing followed live aim instead of the locked attack direction.");
        Require(
            PlayerController.ResolveFacingDirectionForState(
                PlayerController.PlayerState.Move,
                Vector3.Left,
                Vector3.Right,
                Vector3.Back).IsEqualApprox(Vector3.Left),
            "Player move facing did not follow live aim.");

        Require(
            VisualStateDriver.CalculateDirectionalBlend(Vector3.Forward, Vector3.Forward)
                .IsEqualApprox(new Vector2(0.0f, 1.0f)),
            "Forward locomotion did not map to the forward blend axis.");
        Require(
            VisualStateDriver.CalculateDirectionalBlend(Vector3.Right, Vector3.Forward)
                .IsEqualApprox(Vector2.Right),
            "Strafe locomotion did not map to the right blend axis.");
        Require(
            EnemyBase.ResolvePlanarFacingDirection(new Vector3(3.0f, 9.0f, 4.0f))
                .IsEqualApprox(new Vector3(0.6f, 0.0f, 0.8f)),
            "Enemy facing direction retained vertical tilt or was not normalized.");
    }

    private async Task VerifyDeviceSwitching()
    {
        var manager = new InputDeviceManager();
        AddChild(manager);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        manager._Input(new InputEventJoypadMotion
        {
            Axis = JoyAxis.LeftX,
            AxisValue = 0.21f,
        });
        Require(manager.ActiveDevice == InputDeviceManager.DeviceKind.KeyboardMouse,
            "Sub-deadzone stick drift switched input device.");

        manager._Input(new InputEventJoypadMotion
        {
            Axis = JoyAxis.LeftX,
            AxisValue = 0.23f,
        });
        Require(manager.ActiveDevice == InputDeviceManager.DeviceKind.Xbox,
            "Valid gamepad input did not switch input device.");

        manager._Input(new InputEventKey
        {
            PhysicalKeycode = Key.W,
            Pressed = true,
        });
        Require(manager.ActiveDevice == InputDeviceManager.DeviceKind.KeyboardMouse,
            "Keyboard input did not switch input device.");
        manager.QueueFree();
    }

    private async Task VerifyHealthBoundaries()
    {
        var health = new HealthComponent
        {
            MaxHealth = 10.0f,
        };
        var deathCount = 0;
        health.Died += () => deathCount++;
        AddChild(health);

        Require(health.ApplyDamage(4.0f), "Valid damage was rejected.");
        Require(Mathf.IsEqualApprox(health.CurrentHealth, 6.0f), "Damage did not reduce health.");
        Require(health.ApplyDamage(99.0f), "Fatal damage was rejected.");
        Require(Mathf.IsZeroApprox(health.CurrentHealth), "Fatal damage did not clamp health to zero.");
        Require(health.IsDead && deathCount == 1, "Fatal damage did not emit exactly one death.");
        Require(!health.ApplyDamage(1.0f) && deathCount == 1, "Dead actor accepted duplicate damage.");
        Require(!health.Heal(5.0f), "Dead actor was healed.");

        health.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task VerifyHitDeduplicationAndFactionRules()
    {
        var target = new Node3D
        {
            Position = new Vector3(2.0f, 0.0f, 0.0f),
        };
        var health = new HealthComponent
        {
            Name = "Health",
            MaxHealth = 50.0f,
        };
        var hurtbox = new Hurtbox3D
        {
            Name = "Hurtbox",
            Faction = Faction.Enemy,
        };
        target.AddChild(health);
        target.AddChild(hurtbox);
        AddChild(target);

        var hitbox = new Hitbox3D();
        AddChild(hitbox);
        var damage = new DamageInfo(10.0f, Faction.Player, Vector3.Right, 0.0f, "test");
        hitbox.Activate(damage, Vector3.Zero, Vector3.Right, 3.0f, 45.0f);
        Require(hitbox.TryHit(hurtbox), "Valid directional hit was rejected.");
        Require(!hitbox.TryHit(hurtbox), "One attack hit the same target twice.");
        Require(Mathf.IsEqualApprox(health.CurrentHealth, 40.0f), "Duplicate hit changed health.");

        hitbox.Activate(damage, Vector3.Zero, Vector3.Right, 3.0f, 45.0f);
        hurtbox.IsInvulnerable = true;
        Require(!hitbox.TryHit(hurtbox), "Invulnerable hurtbox accepted damage.");
        hurtbox.IsInvulnerable = false;
        hurtbox.Faction = Faction.Player;
        Require(!hitbox.TryHit(hurtbox), "Friendly faction accepted damage.");

        hurtbox.Faction = Faction.Enemy;
        target.Position = new Vector3(-2.0f, 0.0f, 0.0f);
        hitbox.Activate(damage, Vector3.Zero, Vector3.Right, 3.0f, 45.0f);
        Require(!hitbox.TryHit(hurtbox), "Directional slash hit a target behind the player.");

        hitbox.Deactivate();
        hitbox.QueueFree();
        target.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private static void VerifyRunDecisionPriority()
    {
        var bossTrade = PendingRunRequest.BossDefeated | PendingRunRequest.PlayerDefeated;
        Require(
            RunController.DecideNextPhase(RunPhase.MiniBoss, bossTrade) == RunPhase.Victory,
            "Boss/player trade did not resolve to victory.");

        var actTrade = PendingRunRequest.ActCleared | PendingRunRequest.PlayerDefeated;
        Require(
            RunController.DecideNextPhase(RunPhase.ActI, actTrade) == RunPhase.Defeat,
            "ACT I clear/player trade did not resolve to defeat.");

        Require(
            RunController.DecideNextPhase(
                RunPhase.MiniBoss,
                PendingRunRequest.PauseToggle | bossTrade) == RunPhase.Victory,
            "Pause request overrode a terminal result.");
        Require(
            RunController.DecideNextPhase(
                RunPhase.ActI,
                PendingRunRequest.ActCleared) == RunPhase.Mutation1,
            "ACT I clear did not advance to mutation selection.");
    }

    private static void VerifyFailureMessages()
    {
        foreach (var code in Enum.GetValues<RunFailureCode>())
        {
            if (code == RunFailureCode.None)
            {
                continue;
            }

            var message = RunController.GetSafeFailureMessage(code);
            Require(!string.IsNullOrWhiteSpace(message), $"Failure {code} has no safe message.");
            Require(!message.Contains("missing_node", StringComparison.Ordinal),
                $"Failure {code} leaked technical context.");
        }
    }

    private async Task VerifyRunFrameBoundaryAndPauseOwnership()
    {
        var controller = new RunController
        {
            ValidateOnReady = false,
        };
        AddChild(controller);
        Require(controller.CurrentPhase == RunPhase.Title, "Controller did not enter Title after startup.");

        controller.RequestStart();
        Require(controller.CurrentPhase == RunPhase.Title, "Frame N request resolved during frame N.");
        var requestFrame = Engine.GetPhysicsFrames();
        controller.ResolvePendingForFrame(requestFrame);
        Require(controller.CurrentPhase == RunPhase.Title, "Frame N request resolved during frame N.");
        controller.ResolvePendingForFrame(requestFrame + 1);
        Require(controller.CurrentPhase == RunPhase.ActI, "Frame N request did not resolve during N+1.");

        for (var mask = 0; mask < 16; mask++)
        {
            controller.SetPauseReason(PauseReason.Manual, false);
            controller.SetPauseReason(PauseReason.FocusLost, false);
            controller.SetPauseReason(PauseReason.Mutation, false);
            controller.SetPauseReason(PauseReason.HitStop, false);
            controller.SetPauseReason(PauseReason.Manual, (mask & 1) != 0);
            controller.SetPauseReason(PauseReason.FocusLost, (mask & 2) != 0);
            controller.SetPauseReason(PauseReason.Mutation, (mask & 4) != 0);
            controller.SetPauseReason(PauseReason.HitStop, (mask & 8) != 0);
            Require(GetTree().Paused == (mask != 0), $"Pause combination {mask:0000} is incorrect.");
        }

        controller.SetPauseReason(PauseReason.HitStop, false);
        controller.SetPauseReason(PauseReason.Manual, true);
        controller.SetPauseReason(PauseReason.FocusLost, true);
        controller.SetPauseReason(PauseReason.Mutation, true);
        controller.SetPauseReason(PauseReason.Manual, false);
        Require(GetTree().Paused, "Removing one reason incorrectly unpaused the tree.");
        controller.SetPauseReason(PauseReason.FocusLost, false);
        Require(GetTree().Paused, "Removing two reasons incorrectly unpaused the tree.");
        controller.SetPauseReason(PauseReason.Mutation, false);
        Require(!GetTree().Paused, "Removing the final reason did not unpause the tree.");

        controller.RequestActCleared();
        controller.RequestPlayerDefeated();
        var terminalFrame = Engine.GetPhysicsFrames();
        controller.ResolvePendingForFrame(terminalFrame + 1);
        Require(controller.CurrentPhase == RunPhase.Defeat,
            "Same-frame ACT clear/player death did not commit exactly one defeat.");
        var transitionsAfterDefeat = controller.TransitionCount;
        controller.RequestPlayerDefeated();
        controller.ResolvePendingForFrame(terminalFrame + 2);
        Require(controller.TransitionCount == transitionsAfterDefeat &&
            controller.CurrentPhase == RunPhase.Defeat,
            "Terminal state skipped the death-animation hold window.");
        controller.ResolvePendingForFrame(terminalFrame + RunController.TerminalHoldPhysicsFrames + 2);
        Require(controller.TransitionCount == transitionsAfterDefeat + 1 &&
            controller.CurrentPhase == RunPhase.Results,
            "Terminal state did not advance exactly once after the hold window.");

        controller.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        Require(!GetTree().Paused, "Controller cleanup left the tree paused.");
    }

    private async Task VerifyMissingDependencyFailure()
    {
        var fixture = new Node();
        var controller = new RunController
        {
            ValidateOnReady = true,
            LogFailures = false,
            RequiredNodePaths = [new NodePath(".")],
            RequiredInputActions = ["__missing_t2_action__"],
        };
        fixture.AddChild(controller);
        AddChild(fixture);

        Require(controller.CurrentPhase == RunPhase.Failed,
            "Missing startup dependency did not enter Failed.");
        Require(controller.CurrentFailure == RunFailureCode.MissingInputAction,
            "Missing action produced the wrong stable failure code.");
        Require(GetTree().Paused, "Failed state did not fail closed.");

        var transitions = controller.TransitionCount;
        controller.ReportFailure(RunFailureCode.UnexpectedState, "duplicate");
        Require(controller.TransitionCount == transitions, "Repeated failure transitioned more than once.");

        fixture.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        Require(!GetTree().Paused, "Failed fixture cleanup left the tree paused.");
    }

    private async Task VerifyMissingResourceFailure()
    {
        var fixture = new Node();
        var controller = new RunController
        {
            ValidateOnReady = true,
            LogFailures = false,
            RequiredNodePaths = [new NodePath(".")],
            RequiredInputActions = ["move_left"],
            RequiredResourcePaths = ["res://tests/fixtures/definitely-missing.tres"],
        };
        fixture.AddChild(controller);
        AddChild(fixture);

        Require(controller.CurrentPhase == RunPhase.Failed,
            "Missing resource did not enter Failed.");
        Require(controller.CurrentFailure == RunFailureCode.MissingResource,
            "Missing resource produced the wrong stable failure code.");

        fixture.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        Require(!GetTree().Paused, "Missing-resource fixture cleanup left the tree paused.");
    }

    private async Task VerifyPlayerMovement()
    {
        var mainScene = GD.Load<PackedScene>("res://scenes/Main.tscn");
        var main = mainScene.Instantiate<Node3D>();
        AddChild(main);
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);

        var runController = main.GetNode<RunController>("RunController");
        main.GetNode<EncounterController>("EncounterController").ProcessMode = ProcessModeEnum.Disabled;
        runController.RequestStart();
        runController.ResolvePendingForFrame(Engine.GetPhysicsFrames() + 1);
        Require(runController.CurrentPhase == RunPhase.ActI, "Main scene did not enter ACT I.");

        var player = main.GetNode<PlayerController>("Player");
        var start = player.GlobalPosition;
        Input.ActionPress("move_right");
        for (var frame = 0; frame < 8; frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }
        Input.ActionRelease("move_right");

        Require(player.GlobalPosition.DistanceTo(start) > 0.1f,
            "Player did not move from semantic InputMap input.");

        Require(player.BeginRollForDirection(Vector3.Right), "Player could not begin a roll.");
        Require(player.CollisionMask == 1, "Roll did not disable enemy body collision.");
        for (var frame = 0; frame < 32; frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }
        Require(player.State == PlayerController.PlayerState.Move,
            "Roll did not return to Move.");
        Require(player.CollisionMask == 5, "Roll did not restore the normal collision mask.");

        main.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task VerifyCombatSlice()
    {
        var main = GD.Load<PackedScene>("res://scenes/Main.tscn").Instantiate<Node3D>();
        AddChild(main);
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        var controller = main.GetNode<RunController>("RunController");
        main.GetNode<EncounterController>("EncounterController").ProcessMode = ProcessModeEnum.Disabled;
        controller.RequestStart();
        controller.ResolvePendingForFrame(Engine.GetPhysicsFrames() + 1);

        var player = main.GetNode<PlayerController>("Player");
        var dummy = main.GetNode<TrainingDummy>("TrainingDummy");
        dummy.ActivateForTest();
        dummy.AttackRange = 0.0f;
        var dummyHealth = main.GetNode<HealthComponent>("TrainingDummy/Health");
        for (var attack = 0; attack < 3; attack++)
        {
            Require(player.BeginAttackForDirection(Vector3.Right),
                $"Attack {attack + 1} could not start.");
            for (var frame = 0; frame < 55; frame++)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            }
        }

        Require(dummyHealth.IsDead, "Three directional slashes did not kill the training enemy.");
        main.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        Require(!GetTree().Paused, "Combat fixture cleanup left the tree paused.");
    }

    private async Task VerifyPlayerDeathFlow()
    {
        var main = GD.Load<PackedScene>("res://scenes/Main.tscn").Instantiate<Node3D>();
        AddChild(main);
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        var controller = main.GetNode<RunController>("RunController");
        main.GetNode<EncounterController>("EncounterController").ProcessMode = ProcessModeEnum.Disabled;
        controller.RequestStart();
        controller.ResolvePendingForFrame(Engine.GetPhysicsFrames() + 1);

        var playerHurtbox = main.GetNode<Hurtbox3D>("Player/Hurtbox");
        Require(playerHurtbox.TryReceiveHit(
            new DamageInfo(999.0f, Faction.Enemy, Vector3.Left, 0.0f, "fatal_test")),
            "Fatal enemy damage was rejected.");
        controller.ResolvePendingForFrame(Engine.GetPhysicsFrames() + 1);
        Require(controller.CurrentPhase == RunPhase.Defeat,
            "Player death did not enter Defeat.");
        for (var frame = 0; frame < 10; frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }
        Require(controller.CurrentPhase == RunPhase.Defeat,
            "Player death did not preserve a visible death-animation hold.");

        main.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        Require(!GetTree().Paused, "Death fixture cleanup left the tree paused.");
    }

    private async Task VerifyEncounterAndPracticeFlow()
    {
        var main = GD.Load<PackedScene>("res://scenes/Main.tscn").Instantiate<Node3D>();
        AddChild(main);
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        var controller = main.GetNode<RunController>("RunController");
        var encounter = main.GetNode<EncounterController>("EncounterController");
        var enemies = main.GetNode<Node3D>("EnemyContainer");

        controller.RequestStart();
        controller.ResolvePendingForFrame(Engine.GetPhysicsFrames() + 1);
        for (var frame = 0; frame < 34; frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }

        Require(encounter.LivingEnemyCount == 1 &&
            encounter.Slots[0] == EncounterSlotState.Alive,
            "ACT I did not spawn exactly the first slot after 0.5 seconds.");

        var firstEnemy = enemies.GetChildren().OfType<EnemyBase>().Single(enemy => enemy.SlotId == 0);
        encounter.ResolveSlotForTest(0, EnemyResolution.RecoveryAborted);
        firstEnemy.QueueFree();
        for (var frame = 0; frame < 54; frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }

        Require(encounter.Slots[0] == EncounterSlotState.RecoveryAborted,
            "RecoveryAborted was not treated as a terminal slot.");
        Require(encounter.LivingEnemyCount == 2,
            "ACT I did not spawn the second and third slots together.");
        var secondWave = enemies.GetChildren().OfType<EnemyBase>().ToArray();
        Require(secondWave.OfType<ChaserEnemy>().Any(enemy => enemy.TeachingSweep),
            "Second wave did not contain the roll-teaching sweep.");
        Require(secondWave.OfType<ShooterEnemy>().Any(),
            "Second wave did not contain a ranged enemy.");

        foreach (var enemy in secondWave)
        {
            enemy.Health.ApplyDamage(999.0f);
        }
        var deathHeldEnemy = secondWave[0];
        Require(encounter.LivingEnemyCount == 0,
            "Enemy slot resolution did not fire in the fatal-damage frame.");
        for (var frame = 0; frame < 4; frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }
        Require(GodotObject.IsInstanceValid(deathHeldEnemy),
            "Enemy visual node was removed before the death-animation hold elapsed.");
        Require(controller.CurrentPhase == RunPhase.Mutation1,
            "Three terminal ACT I slots did not advance to mutation selection.");

        controller.RequestMutationSelected();
        controller.ResolvePendingForFrame(Engine.GetPhysicsFrames() + 1);
        controller.RequestTransitionCompleted();
        controller.ResolvePendingForFrame(Engine.GetPhysicsFrames() + 1);
        for (var frame = 0; frame < 34; frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }
        Require(controller.CurrentPhase == RunPhase.MutationPractice &&
            encounter.LivingEnemyCount == 2,
            "Mutation selection did not lead to a two-enemy practice wave.");

        foreach (var enemy in enemies.GetChildren().OfType<EnemyBase>().ToArray())
        {
            enemy.Health.ApplyDamage(999.0f);
        }
        for (var frame = 0; frame < 4; frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }
        Require(controller.CurrentPhase == RunPhase.MiniBoss,
            "Practice clear did not advance directly to MiniBoss.");

        main.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        Require(!GetTree().Paused, "Encounter fixture cleanup left the tree paused.");
    }

    private async Task VerifyPiercingBoxHitbox()
    {
        var target = new Node3D();
        var health = new HealthComponent { Name = "Health", MaxHealth = 100.0f };
        var hurtbox = new Hurtbox3D { Name = "Hurtbox", Faction = Faction.Enemy };
        target.AddChild(health);
        target.AddChild(hurtbox);
        AddChild(target);

        var hitbox = new Hitbox3D();
        AddChild(hitbox);
        var damage = new DamageInfo(10.0f, Faction.Player, Vector3.Right, 0.0f, "piercing_test");

        hitbox.ActivateBox(damage, Vector3.Zero, Vector3.Right, 3.5f, 0.8f);
        hurtbox.GlobalPosition = new Vector3(2.0f, 0.0f, 0.0f);
        Require(hitbox.TryHit(hurtbox), "A target inside the piercing box was missed.");

        hitbox.ActivateBox(damage, Vector3.Zero, Vector3.Right, 3.5f, 0.8f);
        hurtbox.GlobalPosition = new Vector3(3.49f, 0.0f, 0.0f);
        Require(hitbox.TryHit(hurtbox), "A target at the far end of the piercing box was missed.");

        hitbox.ActivateBox(damage, Vector3.Zero, Vector3.Right, 3.5f, 0.8f);
        hurtbox.GlobalPosition = new Vector3(2.0f, 0.0f, 1.0f);
        Require(!hitbox.TryHit(hurtbox), "A target outside the piercing box width was hit.");

        hitbox.ActivateBox(damage, Vector3.Zero, Vector3.Right, 3.5f, 0.8f);
        hurtbox.GlobalPosition = new Vector3(4.0f, 0.0f, 0.0f);
        Require(!hitbox.TryHit(hurtbox), "A target beyond the piercing box length was hit.");

        hitbox.ActivateBox(damage, Vector3.Zero, Vector3.Right, 3.5f, 0.8f);
        hurtbox.GlobalPosition = new Vector3(-1.0f, 0.0f, 0.0f);
        Require(!hitbox.TryHit(hurtbox), "A target behind the piercing box origin was hit.");

        hitbox.ActivateBox(damage, Vector3.Zero, Vector3.Right, 3.5f, 0.8f);
        hurtbox.GlobalPosition = new Vector3(2.0f, 0.0f, 0.0f);
        Require(hitbox.TryHit(hurtbox), "In-box target was rejected on a fresh box activation.");
        Require(!hitbox.TryHit(hurtbox), "The same target was hit twice within one box pass.");

        hitbox.Activate(damage, Vector3.Zero, Vector3.Right, 3.0f, 45.0f);
        hurtbox.GlobalPosition = new Vector3(2.0f, 0.0f, 0.0f);
        Require(hitbox.TryHit(hurtbox), "Sector mode failed to hit after a prior box activation.");

        hitbox.Deactivate();
        hitbox.QueueFree();
        target.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private static void VerifyMutationDefinitionCatalog()
    {
        var mutations = MutationCatalog.LoadOrdered();
        Require(mutations.Length == 3, "The mutation catalog did not load exactly three definitions.");
        Require(mutations[0].Id == MutationId.WhirlingBlade, "Whirling Blade was not the first candidate.");
        Require(mutations[1].Id == MutationId.Aftershock, "Aftershock was not the second candidate.");
        Require(mutations[2].Id == MutationId.Piercing, "Piercing was not the third candidate.");

        var whirl = mutations[0];
        Require(Mathf.IsEqualApprox(whirl.SecondaryDelaySeconds, 0.18f),
            "Whirling Blade's second-pass delay drifted from spec.");
        Require(Mathf.IsEqualApprox(whirl.DamageMultiplier, 0.6f),
            "Whirling Blade's damage multiplier drifted from spec.");

        var aftershock = mutations[1];
        Require(Mathf.IsEqualApprox(aftershock.EffectRadius, 1.8f), "Aftershock's radius drifted from spec.");
        Require(Mathf.IsEqualApprox(aftershock.EffectDurationSeconds, 0.08f),
            "Aftershock's duration drifted from spec.");
        Require(Mathf.IsEqualApprox(aftershock.DamageMultiplier, 0.7f),
            "Aftershock's damage multiplier drifted from spec.");

        var piercing = mutations[2];
        Require(Mathf.IsEqualApprox(piercing.BoxLength, 3.5f), "Piercing's length drifted from spec.");
        Require(Mathf.IsEqualApprox(piercing.BoxWidth, 0.8f), "Piercing's width drifted from spec.");
    }

    private async Task VerifyWhirlingBladeAttackSequence()
    {
        var main = GD.Load<PackedScene>("res://scenes/Main.tscn").Instantiate<Node3D>();
        AddChild(main);
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        var controller = main.GetNode<RunController>("RunController");
        main.GetNode<EncounterController>("EncounterController").ProcessMode = ProcessModeEnum.Disabled;
        controller.RequestStart();
        controller.ResolvePendingForFrame(Engine.GetPhysicsFrames() + 1);

        var player = main.GetNode<PlayerController>("Player");
        player.SetMutation(MutationId.WhirlingBlade);
        var dummy = main.GetNode<TrainingDummy>("TrainingDummy");
        dummy.ActivateForTest();
        dummy.AttackRange = 0.0f;
        var dummyHealth = main.GetNode<HealthComponent>("TrainingDummy/Health");
        var whirlingTipSocket = main.GetNode<BoneAttachment3D>("Player/VisualRoot/WhirlingTipSocket");

        // The first (primary-blade) pass hits through the swept blade volume
        // at the dummy's authored scene position.
        Require(player.BeginAttackForDirection(Vector3.Right), "Whirling Blade attack could not start.");
        for (var frame = 0;
             frame < 40 && player.State != PlayerController.PlayerState.AttackRecovery;
             frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }
        Require(player.State == PlayerController.PlayerState.AttackRecovery,
            "Whirling Blade did not reach recovery after its first pass.");
        Require(Mathf.IsEqualApprox(dummyHealth.CurrentHealth, dummyHealth.MaxHealth - 20.0f),
            "Whirling Blade's first pass did not deal exactly the base-damage hit through the swept primary blade.");

        // The Whirling second pass swings through its own, differently
        // shaped arc (the authored "whirl_second_hit" clip does not sweep
        // back through the primary blade's path). Reposition the target to
        // the live WhirlingTipSocket position as soon as the second pass's
        // own generation begins, so the swept-volume assertion below tracks
        // the real animated geometry instead of a fixed, arc-blind spot.
        for (var frame = 0; frame < 30 && player.WhirlSecondPassCount == 0; frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }
        Require(player.WhirlSecondPassCount == 1, "Whirling Blade did not fire exactly one second pass.");
        Require(
            main.GetNode<VisualStateDriver>("Player/VisualStateDriver").LastOneShotClip ==
                "whirl_second_hit",
            "Whirling Blade did not trigger its additive visual one-shot.");
        dummy.GlobalPosition = whirlingTipSocket.GlobalPosition;

        for (var frame = 0; frame < 30; frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }
        Require(Mathf.IsEqualApprox(dummyHealth.CurrentHealth, dummyHealth.MaxHealth - 32.0f),
            "Whirling Blade's second pass did not deal its 0.6x-damage hit through the swept Whirling blade.");

        main.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        Require(!GetTree().Paused, "Whirling Blade fixture cleanup left the tree paused.");
    }

    private async Task VerifyPiercingAttackSequence()
    {
        var main = GD.Load<PackedScene>("res://scenes/Main.tscn").Instantiate<Node3D>();
        AddChild(main);
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        var controller = main.GetNode<RunController>("RunController");
        main.GetNode<EncounterController>("EncounterController").ProcessMode = ProcessModeEnum.Disabled;
        controller.RequestStart();
        controller.ResolvePendingForFrame(Engine.GetPhysicsFrames() + 1);

        var player = main.GetNode<PlayerController>("Player");
        player.SetMutation(MutationId.Piercing);
        var dummy = main.GetNode<TrainingDummy>("TrainingDummy");
        dummy.ActivateForTest();
        dummy.AttackRange = 0.0f;
        var dummyHealth = main.GetNode<HealthComponent>("TrainingDummy/Health");

        var offAxisTarget = new Node3D { Position = new Vector3(-4.5f, 0.8f, -2.2f) };
        var offAxisHealth = new HealthComponent { Name = "Health", MaxHealth = 50.0f };
        var offAxisHurtbox = new Hurtbox3D
        {
            Name = "Hurtbox",
            Faction = Faction.Enemy,
            Monitoring = false,
            CollisionLayer = 64,
            CollisionMask = 0,
        };
        var offAxisShape = new CollisionShape3D { Shape = new SphereShape3D { Radius = 0.5f } };
        offAxisTarget.AddChild(offAxisHealth);
        offAxisHurtbox.AddChild(offAxisShape);
        offAxisTarget.AddChild(offAxisHurtbox);
        AddChild(offAxisTarget);
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);

        Require(player.BeginAttackForDirection(Vector3.Right), "Piercing attack could not start.");
        Require(
            main.GetNode<VisualStateDriver>("Player/VisualStateDriver").CurrentClip ==
                "attack_piercing",
            "Piercing did not select its authored narrow-thrust animation.");
        for (var frame = 0; frame < 34; frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }

        Require(player.WhirlSecondPassCount == 0, "Piercing incorrectly triggered a Whirling Blade second pass.");
        Require(Mathf.IsEqualApprox(dummyHealth.CurrentHealth, dummyHealth.MaxHealth - 20.0f),
            "Piercing's thrust did not deal exactly one base-damage hit to the on-axis target within its reach.");
        Require(Mathf.IsEqualApprox(offAxisHealth.CurrentHealth, offAxisHealth.MaxHealth),
            "Piercing's narrow box incorrectly hit a target outside its width; the fan shape leaked through.");

        main.QueueFree();
        offAxisTarget.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        Require(!GetTree().Paused, "Piercing fixture cleanup left the tree paused.");
    }

    private async Task VerifyAftershockTriggerCounts()
    {
        var main = GD.Load<PackedScene>("res://scenes/Main.tscn").Instantiate<Node3D>();
        AddChild(main);
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        var controller = main.GetNode<RunController>("RunController");
        main.GetNode<EncounterController>("EncounterController").ProcessMode = ProcessModeEnum.Disabled;
        controller.RequestStart();
        controller.ResolvePendingForFrame(Engine.GetPhysicsFrames() + 1);

        var player = main.GetNode<PlayerController>("Player");
        player.SetMutation(MutationId.Aftershock);
        player.RollSpeed = 0.0f;
        var dummy = main.GetNode<TrainingDummy>("TrainingDummy");
        dummy.ActivateForTest();
        dummy.AttackRange = 0.0f;
        dummy.GlobalPosition = player.GlobalPosition + new Vector3(1.0f, 0.0f, 0.0f);
        var dummyHealth = main.GetNode<HealthComponent>("TrainingDummy/Health");

        Require(player.BeginRollForDirection(Vector3.Right), "Player could not begin a roll for the aftershock test.");
        for (var frame = 0; frame < 32; frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }

        Require(player.AftershockTriggerCount == 1, "Aftershock did not fire exactly once on a completed roll.");
        Require(
            main.GetNode<VisualStateDriver>("Player/VisualStateDriver").LastOneShotClip ==
                "aftershock_burst",
            "Aftershock did not trigger its additive visual one-shot.");
        Require(Mathf.IsEqualApprox(dummyHealth.CurrentHealth, dummyHealth.MaxHealth - 14.0f),
            "Aftershock's damage did not match the 0.7x design contract.");

        main.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        Require(!GetTree().Paused, "Aftershock fixture cleanup left the tree paused.");

        var interruptedMain = GD.Load<PackedScene>("res://scenes/Main.tscn").Instantiate<Node3D>();
        AddChild(interruptedMain);
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        var interruptedController = interruptedMain.GetNode<RunController>("RunController");
        interruptedMain.GetNode<EncounterController>("EncounterController").ProcessMode = ProcessModeEnum.Disabled;
        interruptedController.RequestStart();
        interruptedController.ResolvePendingForFrame(Engine.GetPhysicsFrames() + 1);

        var interruptedPlayer = interruptedMain.GetNode<PlayerController>("Player");
        interruptedPlayer.SetMutation(MutationId.Aftershock);
        interruptedPlayer.RollSpeed = 0.0f;

        Require(interruptedPlayer.BeginRollForDirection(Vector3.Right),
            "Player could not begin the interrupted roll.");
        var playerHurtbox = interruptedMain.GetNode<Hurtbox3D>("Player/Hurtbox");
        Require(
            playerHurtbox.TryReceiveHit(new DamageInfo(999.0f, Faction.Enemy, Vector3.Left, 0.0f, "fatal_roll_test")),
            "Fatal damage during the vulnerable window was rejected.");
        for (var frame = 0; frame < 32; frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }

        Require(interruptedPlayer.AftershockTriggerCount == 0,
            "A roll interrupted by death still produced an aftershock.");

        interruptedMain.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        Require(!GetTree().Paused, "Interrupted-roll fixture cleanup left the tree paused.");
    }

    private async Task VerifyMutationSelectionWiresIntoGameplayAndRestartClears()
    {
        var main = GD.Load<PackedScene>("res://scenes/Main.tscn").Instantiate<Node3D>();
        AddChild(main);
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        var controller = main.GetNode<RunController>("RunController");
        main.GetNode<EncounterController>("EncounterController").ProcessMode = ProcessModeEnum.Disabled;
        controller.RequestStart();
        controller.ResolvePendingForFrame(Engine.GetPhysicsFrames() + 1);
        controller.RequestActCleared();
        controller.ResolvePendingForFrame(Engine.GetPhysicsFrames() + 1);
        Require(controller.CurrentPhase == RunPhase.Mutation1, "The fixture did not reach mutation selection.");

        var player = main.GetNode<PlayerController>("Player");
        var mutationUi = main.GetNode<MutationSelectUI>("HUD/MutationOverlay");
        mutationUi.ConfirmSelection(0);
        Require(player.SelectedMutation == MutationId.WhirlingBlade,
            "Confirming the first card did not select Whirling Blade on the player.");

        controller.ResolvePendingForFrame(Engine.GetPhysicsFrames() + 1);
        Require(controller.CurrentPhase == RunPhase.TransitionII,
            "Confirming a mutation card did not advance the run past selection.");

        main.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        Require(!GetTree().Paused, "Mutation selection fixture cleanup left the tree paused.");

        var freshMain = GD.Load<PackedScene>("res://scenes/Main.tscn").Instantiate<Node3D>();
        AddChild(freshMain);
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        var freshPlayer = freshMain.GetNode<PlayerController>("Player");
        Require(freshPlayer.SelectedMutation == MutationId.None,
            "A freshly instantiated run retained a mutation from a previous run.");

        freshMain.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task VerifyMutationSelectionUiKeyboardNavigation()
    {
        var main = GD.Load<PackedScene>("res://scenes/Main.tscn").Instantiate<Node3D>();
        AddChild(main);
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        var controller = main.GetNode<RunController>("RunController");
        main.GetNode<EncounterController>("EncounterController").ProcessMode = ProcessModeEnum.Disabled;
        controller.RequestStart();
        controller.ResolvePendingForFrame(Engine.GetPhysicsFrames() + 1);
        controller.RequestActCleared();
        controller.ResolvePendingForFrame(Engine.GetPhysicsFrames() + 1);
        Require(controller.CurrentPhase == RunPhase.Mutation1, "The fixture did not reach mutation selection.");
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);

        var mutationUi = main.GetNode<MutationSelectUI>("HUD/MutationOverlay");
        Require(mutationUi.Visible, "The mutation overlay was not shown during Mutation1.");
        Require(mutationUi.FocusIndex == 0, "The mutation overlay did not default focus to the first card.");

        mutationUi._UnhandledInput(new InputEventAction { Action = "move_right", Pressed = true });
        Require(mutationUi.FocusIndex == 1, "WASD navigation (move_right) did not advance focus to the second card.");
        await AdvancePastInputLock();

        mutationUi._UnhandledInput(new InputEventAction { Action = "ui_left", Pressed = true });
        Require(mutationUi.FocusIndex == 0, "Arrow-key navigation (ui_left) did not move focus back to the first card.");
        await AdvancePastInputLock();

        mutationUi._UnhandledInput(new InputEventAction { Action = "pause", Pressed = true });
        Require(mutationUi.IsConfirmingAbandon, "Escape did not open the abandon-run confirmation.");
        Require(controller.CurrentPhase == RunPhase.Mutation1, "Opening the abandon confirmation changed the run phase.");
        await AdvancePastInputLock();

        mutationUi._UnhandledInput(new InputEventAction { Action = "pause", Pressed = true });
        Require(!mutationUi.IsConfirmingAbandon, "Escape did not cancel the abandon-run confirmation.");
        await AdvancePastInputLock();

        mutationUi._UnhandledInput(new InputEventAction { Action = "ui_accept", Pressed = true });
        var player = main.GetNode<PlayerController>("Player");
        Require(player.SelectedMutation == MutationId.WhirlingBlade,
            "Confirm did not select the focused card (Whirling Blade).");

        main.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        Require(!GetTree().Paused, "Mutation UI fixture cleanup left the tree paused.");
    }

    private async Task AdvancePastInputLock()
    {
        for (var frame = 0; frame < 12; frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }
    }

    private async Task VerifyTitleToResultsVictoryLoop()
    {
        var main = GD.Load<PackedScene>("res://scenes/Main.tscn").Instantiate<Node3D>();
        AddChild(main);
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        var controller = main.GetNode<RunController>("RunController");
        var encounter = main.GetNode<EncounterController>("EncounterController");
        var enemies = main.GetNode<Node3D>("EnemyContainer");

        controller.RequestStart();
        controller.ResolvePendingForFrame(Engine.GetPhysicsFrames() + 1);
        for (var frame = 0; frame < 34; frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }
        Require(controller.CurrentPhase == RunPhase.ActI, "Victory-loop fixture did not reach ACT I.");

        KillLivingEnemies(enemies);
        for (var frame = 0; frame < 54; frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }
        KillLivingEnemies(enemies);
        for (var frame = 0; frame < 4; frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }
        Require(controller.CurrentPhase == RunPhase.Mutation1, "Victory-loop fixture did not reach mutation selection.");

        var mutationUi = main.GetNode<MutationSelectUI>("HUD/MutationOverlay");
        mutationUi.ConfirmSelection(0);
        controller.ResolvePendingForFrame(Engine.GetPhysicsFrames() + 1);
        Require(controller.CurrentPhase == RunPhase.TransitionII,
            "Victory-loop fixture did not enter the real arena transition.");

        var phaseI = main.GetNodeOrNull<NavigationRegion3D>("PhaseI");
        var phaseBoss = main.GetNodeOrNull<NavigationRegion3D>("PhaseBoss");
        var pillars = main.GetNodeOrNull<Node3D>("PhaseGeometry/BossPillars");
        Require(phaseI is not null && phaseBoss is not null,
            "The arena topology regions were not found on the run root.");

        for (var frame = 0; frame < 30; frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            if (controller.CurrentPhase != RunPhase.TransitionII)
            {
                break;
            }
        }

        Require(!phaseI!.Enabled, "The first arena phase was not disabled during the transition.");
        Require(phaseBoss!.Enabled, "The boss arena phase was not enabled during the transition.");
        Require(pillars is not null && pillars.Visible, "The boss pillars were not made visible during the transition.");
        Require(controller.CurrentPhase == RunPhase.MutationPractice,
            "The real navigation-readiness check did not advance the run past the arena transition.");

        for (var frame = 0; frame < 34; frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }
        Require(encounter.LivingEnemyCount == 2, "The mutation practice wave did not spawn after the real transition.");

        KillLivingEnemies(enemies);
        for (var frame = 0; frame < 4; frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }
        Require(controller.CurrentPhase == RunPhase.MiniBoss, "Practice clear did not advance to the mini boss.");

        for (var frame = 0; frame < 34; frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }
        Require(encounter.LivingEnemyCount == 1, "The mini boss did not spawn.");
        var boss = enemies.GetChildren().OfType<EnemyBase>().Single(enemy => enemy.SlotId == 20);
        Require(boss is MiniBoss, "The spawned boss encounter was not a MiniBoss instance.");

        boss.Health.ApplyDamage(9999.0f);
        var reachedVictory = false;
        for (var frame = 0; frame < 20; frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            if (controller.CurrentPhase is RunPhase.Victory or RunPhase.Results)
            {
                reachedVictory = true;
                break;
            }
        }
        Require(reachedVictory, "Boss defeat did not resolve to Victory.");

        for (var frame = 0; frame < 45; frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            if (controller.CurrentPhase == RunPhase.Results)
            {
                break;
            }
        }
        Require(controller.CurrentPhase == RunPhase.Results, "Victory did not advance to Results.");

        main.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        Require(!GetTree().Paused, "Victory-loop fixture cleanup left the tree paused.");
    }

    private async Task VerifyPlayerDefeatDuringMiniBoss()
    {
        var main = GD.Load<PackedScene>("res://scenes/Main.tscn").Instantiate<Node3D>();
        AddChild(main);
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        var controller = main.GetNode<RunController>("RunController");
        var encounter = main.GetNode<EncounterController>("EncounterController");

        controller.RequestStart();
        controller.ResolvePendingForFrame(Engine.GetPhysicsFrames() + 1);
        controller.RequestActCleared();
        controller.ResolvePendingForFrame(Engine.GetPhysicsFrames() + 1);
        var mutationUi = main.GetNode<MutationSelectUI>("HUD/MutationOverlay");
        mutationUi.ConfirmSelection(0);
        controller.ResolvePendingForFrame(Engine.GetPhysicsFrames() + 1);
        Require(controller.CurrentPhase == RunPhase.TransitionII, "Defeat fixture did not reach the arena transition.");

        for (var frame = 0; frame < 30; frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            if (controller.CurrentPhase != RunPhase.TransitionII)
            {
                break;
            }
        }
        Require(controller.CurrentPhase == RunPhase.MutationPractice,
            "Defeat fixture did not clear the real arena transition.");

        controller.RequestPracticeCleared();
        controller.ResolvePendingForFrame(Engine.GetPhysicsFrames() + 1);
        Require(controller.CurrentPhase == RunPhase.MiniBoss, "Defeat fixture did not reach the mini boss.");

        for (var frame = 0; frame < 34; frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }
        Require(encounter.LivingEnemyCount == 1, "The mini boss did not spawn for the defeat fixture.");

        var playerHurtbox = main.GetNode<Hurtbox3D>("Player/Hurtbox");
        Require(
            playerHurtbox.TryReceiveHit(new DamageInfo(999.0f, Faction.Enemy, Vector3.Left, 0.0f, "boss_defeat_test")),
            "Fatal damage during the mini boss fight was rejected.");
        controller.ResolvePendingForFrame(Engine.GetPhysicsFrames() + 1);
        Require(controller.CurrentPhase == RunPhase.Defeat, "Player death during the mini boss did not resolve to Defeat.");

        for (var frame = 0; frame < 45; frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            if (controller.CurrentPhase == RunPhase.Results)
            {
                break;
            }
        }
        Require(controller.CurrentPhase == RunPhase.Results, "Defeat did not advance to Results.");

        main.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        Require(!GetTree().Paused, "Mini boss defeat fixture cleanup left the tree paused.");
    }

    private async Task VerifyVisualStateDriver()
    {
        var fixture = new Node3D();
        var visualRoot = new Node3D { Name = "VisualRoot" };
        var driver = new VisualStateDriver
        {
            Name = "VisualStateDriver",
            WhirlingBaseSocketPath = new NodePath("../VisualRoot/WhirlingBaseSocket"),
            WhirlingTipSocketPath = new NodePath("../VisualRoot/WhirlingTipSocket"),
        };
        var weaponBase = new Node3D { Name = "WeaponBaseSocket" };
        var weaponTip = new Node3D { Name = "WeaponTipSocket" };
        var whirlingBase = new Node3D { Name = "WhirlingBaseSocket" };
        var whirlingTip = new Node3D { Name = "WhirlingTipSocket" };
        visualRoot.AddChild(weaponBase);
        visualRoot.AddChild(weaponTip);
        visualRoot.AddChild(whirlingBase);
        visualRoot.AddChild(whirlingTip);
        fixture.AddChild(visualRoot);
        fixture.AddChild(driver);
        AddChild(fixture);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        driver.SetState("move", true);
        Require(driver.CurrentClip == "move" && driver.CurrentClipLoops,
            "VisualStateDriver did not retain the authoritative base state.");
        driver.SetDirectionalMovement(Vector3.Left, Vector3.Forward, 0.5f);
        Require(Mathf.IsEqualApprox(driver.NormalizedMoveSpeed, 0.5f) &&
            driver.MoveBlend.IsEqualApprox(Vector2.Left),
            "VisualStateDriver did not retain directional locomotion parameters.");
        driver.PlayOneShot("aftershock_burst");
        Require(driver.LastOneShotClip == "aftershock_burst" && driver.OneShotCount == 1,
            "VisualStateDriver did not fire an additive one-shot.");
        Require(
            driver.TryResolvePrimaryBladeSockets(out var resolvedWeaponBase, out var resolvedWeaponTip) &&
            resolvedWeaponBase == weaponBase && resolvedWeaponTip == weaponTip,
            "VisualStateDriver did not resolve the complete primary blade socket pair.");
        Require(
            driver.TryResolveWhirlingBladeSockets(out var resolvedWhirlingBase, out var resolvedWhirlingTip) &&
            resolvedWhirlingBase == whirlingBase && resolvedWhirlingTip == whirlingTip,
            "VisualStateDriver did not resolve the complete Whirling blade socket pair.");

        weaponBase.Name = "DetachedWeaponBaseSocket";
        Require(
            !driver.TryResolvePrimaryBladeSockets(out _, out _) &&
            driver.MissingPrimaryBladeSocketPairFallbackCount == 1,
            "A missing primary blade base did not select and report static fallback.");
        driver.TryResolvePrimaryBladeSockets(out _, out _);
        Require(driver.MissingPrimaryBladeSocketPairFallbackCount == 1,
            "A missing primary blade pair warned more than once.");
        weaponBase.Name = "WeaponBaseSocket";

        whirlingTip.Name = "DetachedWhirlingTipSocket";
        Require(
            !driver.TryResolveWhirlingBladeSockets(out _, out _) &&
            driver.MissingWhirlingBladeSocketPairFallbackCount == 1,
            "A missing Whirling blade tip did not select and report static fallback.");
        driver.TryResolveWhirlingBladeSockets(out _, out _);
        Require(driver.MissingWhirlingBladeSocketPairFallbackCount == 1,
            "A missing Whirling blade pair warned more than once.");
        whirlingTip.Name = "WhirlingTipSocket";

        driver.SetState("hurt", false);
        Require(Mathf.IsEqualApprox(driver.HitFlashStrength, 1.0f),
            "Hurt state did not begin the shared hit-reaction flash.");
        driver.SetState("move", true);
        driver.PlayHitReaction();
        Require(driver.HitReactionCount == 1 && driver.CurrentClip == "move",
            "Hit reaction did not fire independently of the authoritative base state.");
        await ToSignal(GetTree().CreateTimer(0.2), SceneTreeTimer.SignalName.Timeout);
        Require(driver.HitFlashStrength < 0.1f,
            "Hit-reaction flash did not decay without changing gameplay timing.");

        fixture.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task VerifyPresentationStructure()
    {
        var main = GD.Load<PackedScene>("res://scenes/Main.tscn").Instantiate<Node3D>();
        AddChild(main);
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);

        var presentation = main.GetNode<PresentationDirector>("PresentationDirector");
        var player = main.GetNode<PlayerController>("Player");
        var playerVisualState = main.GetNode<VisualStateDriver>("Player/VisualStateDriver");
        var playerModel = main.GetNode<Node3D>("Player/VisualRoot/G1Proxy");
        var playerSkeleton =
            main.GetNode<Skeleton3D>("Player/VisualRoot/G1Proxy/PlayerRig/Skeleton3D");
        var playerAnimationTree =
            main.GetNode<PlayerAnimationTree>("Player/VisualRoot/AnimationTree");
        Require(playerModel.Scale.IsEqualApprox(Vector3.One),
            "G1 player model was not imported at unit scale.");
        Require(playerAnimationTree.ContractReady,
            $"G1 player animation contract was incomplete: " +
            $"{string.Join(", ", playerAnimationTree.MissingClips)}.");
        Require(playerSkeleton.GetBoneCount() <= 64,
            $"G1 player exceeded the 64-bone budget ({playerSkeleton.GetBoneCount()}).");
        foreach (var requiredBone in new[]
                 {
                     "Root",
                     "Body",
                     "Core",
                     "WeaponArm",
                     "WeaponBase",
                     "WeaponTip",
                     "WhirlingBladeBase",
                     "WhirlingBladeTip",
                     "Restraint",
                     "MutationWhirl",
                     "MutationPierce",
                     "AftershockEmitter",
                 })
        {
            Require(playerSkeleton.FindBone(requiredBone) >= 0,
                $"G1 player skeleton was missing required bone {requiredBone}.");
        }

        foreach (var (socketPath, boneName) in new[]
                 {
                     ("Player/VisualRoot/FXCoreSocket", "Core"),
                     ("Player/VisualRoot/WeaponBaseSocket", "WeaponBase"),
                     ("Player/VisualRoot/WeaponTipSocket", "WeaponTip"),
                     ("Player/VisualRoot/WhirlingBaseSocket", "WhirlingBladeBase"),
                     ("Player/VisualRoot/WhirlingTipSocket", "WhirlingBladeTip"),
                     ("Player/VisualRoot/RestraintSocket", "Restraint"),
                 })
        {
            var socket = main.GetNode<BoneAttachment3D>(socketPath);
            Require(socket.UseExternalSkeleton && socket.BoneName == boneName,
                $"{socket.Name} was not bound to the stable {boneName} bone contract.");
        }
        var whirlingBaseSocket =
            main.GetNode<BoneAttachment3D>("Player/VisualRoot/WhirlingBaseSocket");
        var whirlingTipSocket =
            main.GetNode<BoneAttachment3D>("Player/VisualRoot/WhirlingTipSocket");
        Require(
            playerVisualState.TryResolvePrimaryBladeSockets(
                out var primaryBladeBase,
                out var primaryBladeTip) &&
            primaryBladeBase == main.GetNode<Node3D>("Player/VisualRoot/WeaponBaseSocket") &&
            primaryBladeTip == main.GetNode<Node3D>("Player/VisualRoot/WeaponTipSocket"),
            "Player primary blade socket pair did not resolve after scene instantiation.");
        Require(
            playerVisualState.TryResolveWhirlingBladeSockets(
                out var whirlingBladeBase,
                out var whirlingBladeTip) &&
            whirlingBladeBase == whirlingBaseSocket &&
            whirlingBladeTip == whirlingTipSocket,
            "Player Whirling blade socket pair did not resolve after scene instantiation.");

        var repeatedMain = GD.Load<PackedScene>("res://scenes/Main.tscn").Instantiate<Node3D>();
        AddChild(repeatedMain);
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        var repeatedPlayerVisualState =
            repeatedMain.GetNode<VisualStateDriver>("Player/VisualStateDriver");
        Require(
            repeatedPlayerVisualState.TryResolvePrimaryBladeSockets(out _, out _) &&
            repeatedPlayerVisualState.TryResolveWhirlingBladeSockets(out _, out _),
            "Player blade socket pairs did not resolve after repeated scene instantiation.");
        repeatedMain.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        var playerMeshes = DescendantsOfType<MeshInstance3D>(playerModel).ToArray();
        var triangleCount = playerMeshes.Sum(
            meshInstance => meshInstance.Mesh?.GetFaces().Length / 3 ?? 0);
        Require(triangleCount <= 25_000,
            $"G1 player exceeded the 25k triangle budget ({triangleCount}).");
        var materialIds = new HashSet<ulong>();
        foreach (var meshInstance in playerMeshes)
        {
            if (meshInstance.Mesh is null)
            {
                continue;
            }
            for (var surface = 0; surface < meshInstance.Mesh.GetSurfaceCount(); surface++)
            {
                var material = meshInstance.Mesh.SurfaceGetMaterial(surface);
                if (material is not null)
                {
                    materialIds.Add(material.GetInstanceId());
                }
            }
        }
        Require(materialIds.Count <= 2,
            $"G1 player exceeded the two-material budget ({materialIds.Count}).");
        var playerMaterialFamilies = new HashSet<string>(StringComparer.Ordinal);
        foreach (var material in playerMeshes
                     .Where(mesh => mesh.Mesh is not null)
                     .SelectMany(mesh => Enumerable.Range(0, mesh.Mesh!.GetSurfaceCount())
                         .Select(surface => mesh.Mesh.SurfaceGetMaterial(surface)))
                     .Where(material => material is not null))
        {
            playerMaterialFamilies.Add(material!.ResourceName);
        }

        foreach (var (partPath, boneName, authoredAnchor) in new[]
                 {
                     (
                         "Player/VisualRoot/MutationParts/WhirlingBlade",
                         "MutationWhirl",
                         "SecondaryCeramicBlade"
                     ),
                     (
                         "Player/VisualRoot/MutationParts/Aftershock",
                         "AftershockEmitter",
                         "EmitterSpine"
                     ),
                     (
                         "Player/VisualRoot/MutationParts/PiercingThrust",
                         "MutationPierce",
                         "NeedleCeramic"
                     ),
                 })
        {
            var part = main.GetNode<BoneAttachment3D>(partPath);
            Require(part.UseExternalSkeleton && part.BoneName == boneName,
                $"{part.Name} was not attached to its authored mutation bone {boneName}.");
            var partMeshes = DescendantsOfType<MeshInstance3D>(part).ToArray();
            var partTriangleCount = partMeshes.Sum(
                meshInstance => meshInstance.Mesh?.GetFaces().Length / 3 ?? 0);
            Require(partTriangleCount > 0,
                $"{part.Name} remained an empty mutation placeholder.");
            Require(triangleCount + partTriangleCount <= 25_000,
                $"{part.Name} exceeded the 25k active-form player budget " +
                $"({triangleCount + partTriangleCount}).");
            Require(part.FindChild(authoredAnchor, true, false) is MeshInstance3D,
                $"{part.Name} was missing authored anchor geometry {authoredAnchor}.");
            foreach (var partMesh in partMeshes)
            {
                if (partMesh.Mesh is null)
                {
                    continue;
                }
                Require(partMesh.Mesh.GetSurfaceCount() <= 1,
                    $"{part.Name} introduced more than one material slot on a mutation mesh.");
                for (var surface = 0; surface < partMesh.Mesh.GetSurfaceCount(); surface++)
                {
                    var material = partMesh.Mesh.SurfaceGetMaterial(surface);
                    if (material is not null)
                    {
                        playerMaterialFamilies.Add(material.ResourceName);
                    }
                }
            }
        }
        Require(
            playerMaterialFamilies.SetEquals(
                ["MAT_PlayerBodyAtlas", "MAT_PlayerCore"]),
            $"G4 player mutation forms drifted from the two approved material families " +
            $"({string.Join(", ", playerMaterialFamilies)}).");
        Require(playerModel.FindChild("CoreBeacon", true, false) is MeshInstance3D,
            "G1 player was missing the top-readable cyan CoreBeacon anchor.");
        Require(playerVisualState.CurrentClip == "idle",
            "Player visual state bridge did not initialize.");
        player.SetMutation(MutationId.Aftershock);
        Require(main.GetNode<Node3D>("Player/VisualRoot/MutationParts/Aftershock").Visible &&
            !main.GetNode<Node3D>("Player/VisualRoot/MutationParts/WhirlingBlade").Visible &&
            !main.GetNode<Node3D>("Player/VisualRoot/MutationParts/PiercingThrust").Visible,
            "Mutation selection did not switch the authored visual branch exclusively.");
        player.SetMutation(MutationId.WhirlingBlade);
        Require(main.GetNode<Node3D>("Player/VisualRoot/MutationParts/WhirlingBlade").Visible &&
            !main.GetNode<Node3D>("Player/VisualRoot/MutationParts/Aftershock").Visible &&
            !main.GetNode<Node3D>("Player/VisualRoot/MutationParts/PiercingThrust").Visible,
            "Whirling Blade did not exclusively reveal its authored geometry.");
        Require(playerModel.FindChild("CeramicBlade", true, false) is Node3D
            {
                Visible: true,
            },
            "Whirling Blade incorrectly removed the persistent primary blade.");
        player.SetMutation(MutationId.Piercing);
        Require(main.GetNode<Node3D>("Player/VisualRoot/MutationParts/PiercingThrust").Visible &&
            !main.GetNode<Node3D>("Player/VisualRoot/MutationParts/WhirlingBlade").Visible &&
            !main.GetNode<Node3D>("Player/VisualRoot/MutationParts/Aftershock").Visible,
            "Piercing did not exclusively reveal its authored geometry.");
        Require(playerModel.FindChild("CeramicBlade", true, false) is Node3D
            {
                Visible: false,
            },
            "Piercing did not replace the wide base blade silhouette.");
        Require(!main.GetNode<Control>("HUD/DebugPanel").Visible, "Debug HUD remained visible in the presentation build.");
        Require(main.GetNode<Control>("HUD/ContextHUD").Visible, "Mutation/input context HUD was missing.");
        Require(main.GetNode<Node3D>("ArenaBoundary").GetChildCount() == 4, "Arena boundary did not have four readable edges.");
        Require(main.GetNode<OmniLight3D>("SafePad/SafePadLight").LightEnergy > 0.0f, "Safe pad had no light cue.");

        presentation.PlayPlayerAttack(false);
        Require(presentation.LastCue == "player_slash" && presentation.CueCount > 0,
            "Presentation audio cue did not register.");
        Require(main.GetNode<AudioStreamPlayer>("PresentationDirector/Audio0").Stream is AudioStreamWav,
            "Presentation cue did not generate a playable audio stream.");

        var projectile = new EnemyProjectile();
        projectile.AddChild(new CollisionShape3D { Shape = new SphereShape3D { Radius = 0.2f } });
        main.GetNode<Node3D>("EnemyContainer").AddChild(projectile);
        projectile.Initialize(Vector3.Right, 0.0f, 1.0f);
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        Require(projectile.GetNodeOrNull<MeshInstance3D>("ProjectileVisual") is not null,
            "Enemy projectile remained visually invisible.");
        Require(projectile.GetNodeOrNull<OmniLight3D>("ProjectileGlow") is not null,
            "Enemy projectile had no glow cue.");

        var controller = main.GetNode<RunController>("RunController");
        main.GetNode<EncounterController>("EncounterController").ProcessMode = ProcessModeEnum.Disabled;

        var shooter = GD.Load<PackedScene>("res://scenes/enemies/ShooterEnemy.tscn")
            .Instantiate<ShooterEnemy>();
        main.GetNode<Node3D>("EnemyContainer").AddChild(shooter);
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        var shooterModel = shooter.GetNode<Node3D>("VisualRoot/G2Proxy");
        var shooterSkeleton =
            shooter.GetNode<Skeleton3D>("VisualRoot/G2Proxy/ShooterRig/Skeleton3D");
        var shooterAnimationTree =
            shooter.GetNode<ShooterAnimationTree>("VisualRoot/AnimationTree");
        var shooterVisualState = shooter.GetNode<VisualStateDriver>("VisualStateDriver");
        Require(shooterModel.Scale.IsEqualApprox(Vector3.One),
            "G2 shooter model was not imported at unit scale.");
        Require(shooterAnimationTree.ContractReady,
            $"G2 shooter animation contract was incomplete: " +
            $"{string.Join(", ", shooterAnimationTree.MissingClips)}.");
        var shooterBaseClip = shooterVisualState.CurrentClip;
        Require(shooter.Health.ApplyDamage(1.0f) &&
            shooterVisualState.HitReactionCount == 1 &&
            shooterVisualState.CurrentClip == shooterBaseClip &&
            shooterAnimationTree.Get("parameters/hit_reaction/request").AsInt32() == 1,
            "G2 shooter damage did not layer hurt feedback over its authoritative AI state.");
        Require(shooterSkeleton.GetBoneCount() <= 56,
            $"G2 shooter exceeded the 56-bone budget ({shooterSkeleton.GetBoneCount()}).");
        foreach (var requiredBone in new[]
                 {
                     "Root",
                     "Body",
                     "Core",
                     "WeaponArm",
                     "WeaponTip",
                     "Restraint",
                 })
        {
            Require(shooterSkeleton.FindBone(requiredBone) >= 0,
                $"G2 shooter skeleton was missing required bone {requiredBone}.");
        }

        foreach (var (socketPath, boneName) in new[]
                 {
                     ("VisualRoot/FXCoreSocket", "Core"),
                     ("VisualRoot/WeaponTipSocket", "WeaponTip"),
                     ("VisualRoot/RestraintSocket", "Restraint"),
                 })
        {
            var socket = shooter.GetNode<BoneAttachment3D>(socketPath);
            Require(socket.UseExternalSkeleton && socket.BoneName == boneName,
                $"Shooter {socket.Name} was not bound to the stable {boneName} contract.");
        }

        var shooterMeshes = DescendantsOfType<MeshInstance3D>(shooterModel).ToArray();
        var shooterTriangleCount = shooterMeshes.Sum(
            meshInstance => meshInstance.Mesh?.GetFaces().Length / 3 ?? 0);
        Require(shooterTriangleCount <= 18_000,
            $"G2 shooter exceeded the 18k triangle budget ({shooterTriangleCount}).");
        var shooterMaterialIds = new HashSet<ulong>();
        foreach (var meshInstance in shooterMeshes)
        {
            if (meshInstance.Mesh is null)
            {
                continue;
            }
            for (var surface = 0; surface < meshInstance.Mesh.GetSurfaceCount(); surface++)
            {
                var material = meshInstance.Mesh.SurfaceGetMaterial(surface);
                if (material is not null)
                {
                    shooterMaterialIds.Add(material.GetInstanceId());
                }
            }
        }
        Require(shooterMaterialIds.Count <= 2,
            $"G2 shooter exceeded the two-material budget ({shooterMaterialIds.Count}).");

        var weaponTipSocket = shooter.GetNode<BoneAttachment3D>("VisualRoot/WeaponTipSocket");
        Require(shooter.ResolveProjectileOriginForTest().IsEqualApprox(weaponTipSocket.GlobalPosition),
            "Shooter projectile origin ignored the rigged WeaponTipSocket.");
        Require(shooter.MissingWeaponTipFallbackCount == 0,
            "Shooter used its graybox projectile fallback despite having a G2 socket.");
        weaponTipSocket.Name = "DetachedWeaponTipSocket";
        var fallbackOrigin = shooter.ResolveProjectileOriginForTest();
        Require(fallbackOrigin.IsEqualApprox(shooter.GlobalPosition + Vector3.Up * 0.2f) &&
            shooter.MissingWeaponTipFallbackCount == 1,
            "Missing WeaponTipSocket did not use and report the graybox fallback.");
        shooter.ResolveProjectileOriginForTest();
        Require(shooter.MissingWeaponTipFallbackCount == 1,
            "Missing WeaponTipSocket warning was emitted more than once per enemy.");
        weaponTipSocket.Name = "WeaponTipSocket";
        shooter.FaceDirectionForTest(Vector3.Right);
        var shooterForward =
            shooter.GetNode<Node3D>("VisualRoot").GlobalBasis * Vector3.Forward;
        Require(shooterForward.Normalized().IsEqualApprox(Vector3.Right),
            "Enemy visual root did not rotate toward its target direction.");
        shooter.QueueFree();

        var chaser = GD.Load<PackedScene>("res://scenes/enemies/ChaserEnemy.tscn")
            .Instantiate<ChaserEnemy>();
        main.GetNode<Node3D>("EnemyContainer").AddChild(chaser);
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        var chaserModel = chaser.GetNode<Node3D>("VisualRoot/G3Proxy");
        var chaserSkeleton =
            chaser.GetNode<Skeleton3D>("VisualRoot/G3Proxy/ChaserRig/Skeleton3D");
        var chaserAnimationTree =
            chaser.GetNode<ChaserAnimationTree>("VisualRoot/AnimationTree");
        var chaserVisualState = chaser.GetNode<VisualStateDriver>("VisualStateDriver");
        Require(chaserModel.Scale.IsEqualApprox(Vector3.One),
            "G3 chaser model was not imported at unit scale.");
        Require(chaserAnimationTree.ContractReady,
            $"G3 chaser animation contract was incomplete: " +
            $"{string.Join(", ", chaserAnimationTree.MissingClips)}.");
        var chaserBaseClip = chaserVisualState.CurrentClip;
        Require(chaser.Health.ApplyDamage(1.0f) &&
            chaserVisualState.HitReactionCount == 1 &&
            chaserVisualState.CurrentClip == chaserBaseClip &&
            chaserAnimationTree.Get("parameters/hit_reaction/request").AsInt32() == 1,
            "G3 chaser damage did not layer hurt feedback over its authoritative AI state.");
        Require(chaserSkeleton.GetBoneCount() <= 56,
            $"G3 chaser exceeded the 56-bone budget ({chaserSkeleton.GetBoneCount()}).");
        foreach (var requiredBone in new[]
                 {
                     "Root",
                     "Body",
                     "Core",
                     "WeaponArm",
                     "WeaponTip",
                     "Restraint",
                 })
        {
            Require(chaserSkeleton.FindBone(requiredBone) >= 0,
                $"G3 chaser skeleton was missing required bone {requiredBone}.");
        }

        foreach (var (socketPath, boneName) in new[]
                 {
                     ("VisualRoot/FXCoreSocket", "Core"),
                     ("VisualRoot/WeaponTipSocket", "WeaponTip"),
                     ("VisualRoot/RestraintSocket", "Restraint"),
                 })
        {
            var socket = chaser.GetNode<BoneAttachment3D>(socketPath);
            Require(socket.UseExternalSkeleton && socket.BoneName == boneName,
                $"Chaser {socket.Name} was not bound to the stable {boneName} contract.");
        }

        var chaserMeshes = DescendantsOfType<MeshInstance3D>(chaserModel).ToArray();
        var chaserTriangleCount = chaserMeshes.Sum(
            meshInstance => meshInstance.Mesh?.GetFaces().Length / 3 ?? 0);
        Require(chaserTriangleCount <= 18_000,
            $"G3 chaser exceeded the 18k triangle budget ({chaserTriangleCount}).");
        var chaserMaterialIds = new HashSet<ulong>();
        foreach (var meshInstance in chaserMeshes)
        {
            if (meshInstance.Mesh is null)
            {
                continue;
            }
            for (var surface = 0; surface < meshInstance.Mesh.GetSurfaceCount(); surface++)
            {
                var material = meshInstance.Mesh.SurfaceGetMaterial(surface);
                if (material is not null)
                {
                    chaserMaterialIds.Add(material.GetInstanceId());
                }
            }
        }
        Require(chaserMaterialIds.Count <= 2,
            $"G3 chaser exceeded the two-material budget ({chaserMaterialIds.Count}).");
        Require(chaserModel.FindChild("CoreBeacon", true, false) is MeshInstance3D,
            "G3 chaser was missing the top-readable red CoreBeacon anchor.");
        chaser.QueueFree();

        var boss = GD.Load<PackedScene>("res://scenes/enemies/MiniBoss.tscn")
            .Instantiate<MiniBoss>();
        main.GetNode<Node3D>("EnemyContainer").AddChild(boss);
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        var bossModel = boss.GetNode<Node3D>("VisualRoot/G4Proxy");
        var bossSkeleton =
            boss.GetNode<Skeleton3D>("VisualRoot/G4Proxy/BossRig/Skeleton3D");
        var bossAnimationTree =
            boss.GetNode<BossAnimationTree>("VisualRoot/AnimationTree");
        var bossVisualState = boss.GetNode<VisualStateDriver>("VisualStateDriver");
        Require(bossModel.Scale.IsEqualApprox(Vector3.One),
            "G4 boss model was not imported at unit scale.");
        Require(bossAnimationTree.ContractReady,
            $"G4 boss animation contract was incomplete: " +
            $"{string.Join(", ", bossAnimationTree.MissingClips)}.");
        var bossBaseClip = bossVisualState.CurrentClip;
        Require(boss.Health.ApplyDamage(1.0f) &&
            bossVisualState.HitReactionCount == 1 &&
            bossVisualState.CurrentClip == bossBaseClip &&
            bossAnimationTree.Get("parameters/hit_reaction/request").AsInt32() == 1,
            "G4 boss damage did not layer hurt feedback over its authoritative AI state.");
        Require(bossSkeleton.GetBoneCount() <= 96,
            $"G4 boss exceeded the 96-bone budget ({bossSkeleton.GetBoneCount()}).");
        foreach (var requiredBone in new[]
                 {
                     "Root",
                     "Body",
                     "Core",
                     "WeaponArm",
                     "WeaponTip",
                     "Restraint",
                 })
        {
            Require(bossSkeleton.FindBone(requiredBone) >= 0,
                $"G4 boss skeleton was missing required bone {requiredBone}.");
        }

        foreach (var (socketPath, boneName) in new[]
                 {
                     ("VisualRoot/FXCoreSocket", "Core"),
                     ("VisualRoot/WeaponTipSocket", "WeaponTip"),
                     ("VisualRoot/RestraintSocket", "Restraint"),
                 })
        {
            var socket = boss.GetNode<BoneAttachment3D>(socketPath);
            Require(socket.UseExternalSkeleton && socket.BoneName == boneName,
                $"Boss {socket.Name} was not bound to the stable {boneName} contract.");
        }

        var bossMeshes = DescendantsOfType<MeshInstance3D>(bossModel).ToArray();
        var bossTriangleCount = bossMeshes.Sum(
            meshInstance => meshInstance.Mesh?.GetFaces().Length / 3 ?? 0);
        Require(bossTriangleCount <= 45_000,
            $"G4 boss exceeded the 45k triangle budget ({bossTriangleCount}).");
        var bossMaterialIds = new HashSet<ulong>();
        foreach (var meshInstance in bossMeshes)
        {
            if (meshInstance.Mesh is null)
            {
                continue;
            }
            for (var surface = 0; surface < meshInstance.Mesh.GetSurfaceCount(); surface++)
            {
                var material = meshInstance.Mesh.SurfaceGetMaterial(surface);
                if (material is not null)
                {
                    bossMaterialIds.Add(material.GetInstanceId());
                }
            }
        }
        Require(bossMaterialIds.Count <= 2,
            $"G4 boss exceeded the two-material budget ({bossMaterialIds.Count}).");
        Require(bossModel.FindChild("CoreBeacon", true, false) is MeshInstance3D,
            "G4 boss was missing the top-readable multi-core beacon anchor.");
        var bossWeaponTip = boss.GetNode<BoneAttachment3D>("VisualRoot/WeaponTipSocket");
        Require(boss.ResolveProjectileOriginForTest().IsEqualApprox(bossWeaponTip.GlobalPosition),
            "Boss projectile origin ignored the rigged WeaponTipSocket.");
        Require(boss.MissingWeaponTipFallbackCount == 0,
            "Boss used its graybox projectile fallback despite having a G4 socket.");
        boss.QueueFree();

        controller.RequestStart();
        controller.ResolvePendingForFrame(Engine.GetPhysicsFrames() + 1);
        controller.RequestActCleared();
        controller.ResolvePendingForFrame(Engine.GetPhysicsFrames() + 1);
        main.GetNode<MutationSelectUI>("HUD/MutationOverlay").ConfirmSelection(0);
        controller.ResolvePendingForFrame(Engine.GetPhysicsFrames() + 1);
        for (var frame = 0; frame < 4 && !presentation.BossPaletteActive; frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }
        Require(presentation.BossPaletteActive, "Arena transition did not activate the boss presentation palette.");
        Require(main.GetNode<MeshInstance3D>("BossFloorGlow").Visible, "Arena transition did not reveal the boss floor state.");
        Require(main.GetNode<Control>("HUD/TransitionOverlay").Visible, "Arena transition had no in-world presentation banner.");
        Require(
            main.GetNodeOrNull<Node>("T8RehearsalExportSmoke") is not null,
            "The T8 repeated-run rehearsal was not attached to the exported main scene.");
        Require(
            main.GetNodeOrNull<Node>("T8PerformanceSmoke") is not null,
            "The T8 performance route was not attached to the exported main scene.");
        Require(
            main.GetNodeOrNull<Node>("GXWeaponAlignmentSmoke") is not null,
            "The player/chaser/boss weapon alignment harness was not attached to the exported main scene.");
        Require(
            main.GetNodeOrNull<Node>("G2ShooterInterfaceSmoke") is not null,
            "The G2 shooter interface harness was not attached to the exported main scene.");

        main.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        Require(!GetTree().Paused, "Presentation fixture cleanup left the tree paused.");
    }

    private async Task VerifyMeleeAttackWindowPlayback()
    {
        var mainA = GD.Load<PackedScene>("res://scenes/Main.tscn").Instantiate<Node3D>();
        var mainB = GD.Load<PackedScene>("res://scenes/Main.tscn").Instantiate<Node3D>();
        AddChild(mainA);
        AddChild(mainB);
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);

        var treeA = mainA.GetNode<PlayerAnimationTree>("Player/VisualRoot/AnimationTree");
        var treeB = mainB.GetNode<PlayerAnimationTree>("Player/VisualRoot/AnimationTree");
        Require(
            treeA.CallbackModeProcess == AnimationMixer.AnimationCallbackModeProcess.Physics &&
            treeB.CallbackModeProcess == AnimationMixer.AnimationCallbackModeProcess.Physics,
            "PlayerAnimationTree did not default to physics callback processing.");

        var baseSpec = MeleeAttackWindowSpecTable.ForKind(MeleeAttackKind.Base);
        Require(
            treeA.TryRequestMeleePlayback(baseSpec, out var genA1) && genA1 == 1,
            "The first melee generation on instance A was not 1.");
        Require(
            treeB.TryRequestMeleePlayback(baseSpec, out var genB1) && genB1 == 1,
            "A second PlayerAnimationTree instance did not own an independent generation counter.");
        treeA.CancelMeleePlayback(genA1);
        treeB.CancelMeleePlayback(genB1);

        var eventsA = new List<MeleeBoundaryEvent>();
        treeA.MeleeBoundaryCrossed += eventsA.Add;
        var unavailableA = new List<ulong>();
        treeA.MeleePlaybackUnavailable += unavailableA.Add;

        foreach (var kind in new[]
                 {
                     MeleeAttackKind.Base,
                     MeleeAttackKind.Piercing,
                     MeleeAttackKind.WhirlingFirst,
                     MeleeAttackKind.WhirlingSecond,
                 })
        {
            eventsA.Clear();
            var spec = MeleeAttackWindowSpecTable.ForKind(kind);
            Require(treeA.TryRequestMeleePlayback(spec, out var generation),
                $"{kind} melee playback was rejected by a contract-ready animation tree.");
            for (var frame = 0; frame < 90 && eventsA.Count < 2; frame++)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            }
            Require(
                eventsA.Count == 2 &&
                eventsA[0].Generation == generation && eventsA[0].Kind == kind &&
                eventsA[0].Boundary == MeleeBoundaryType.Begin &&
                eventsA[1].Generation == generation && eventsA[1].Kind == kind &&
                eventsA[1].Boundary == MeleeBoundaryType.End,
                $"{kind} melee path did not deliver an ordered Begin/End pair for its own generation.");
            Require(
                Mathf.Abs(eventsA[0].AnimationPositionSeconds - spec.BeginSeconds) <= 0.05f &&
                Mathf.Abs(eventsA[1].AnimationPositionSeconds - spec.EndSeconds) <= 0.05f,
                $"{kind} melee boundaries fired far from their spec positions " +
                $"(begin={eventsA[0].AnimationPositionSeconds}, end={eventsA[1].AnimationPositionSeconds}).");
        }

        // A new attack cannot receive callbacks from the previous playback,
        // even after the superseded generation already delivered Begin.
        eventsA.Clear();
        Require(treeA.TryRequestMeleePlayback(baseSpec, out var staleGeneration),
            "Could not start the melee playback meant to be superseded.");
        for (var frame = 0; frame < 20 && eventsA.Count < 1; frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }
        Require(
            eventsA.Count == 1 && eventsA[0].Generation == staleGeneration &&
            eventsA[0].Boundary == MeleeBoundaryType.Begin,
            "Superseded fixture did not reach its Begin crossing before being superseded.");

        var piercingSpec = MeleeAttackWindowSpecTable.ForKind(MeleeAttackKind.Piercing);
        Require(
            treeA.TryRequestMeleePlayback(piercingSpec, out var supersedingGeneration) &&
            supersedingGeneration != staleGeneration,
            "Superseding melee playback did not allocate a fresh generation.");
        for (var frame = 0; frame < 90 && eventsA.Count < 3; frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }
        Require(
            eventsA.Count == 3 &&
            eventsA[1].Generation == supersedingGeneration && eventsA[1].Kind == MeleeAttackKind.Piercing &&
            eventsA[1].Boundary == MeleeBoundaryType.Begin &&
            eventsA[2].Generation == supersedingGeneration && eventsA[2].Kind == MeleeAttackKind.Piercing &&
            eventsA[2].Boundary == MeleeBoundaryType.End,
            "The superseding melee playback did not deliver its own Begin/End pair.");
        Require(
            !eventsA.Exists(evt => evt.Generation == staleGeneration && evt.Boundary == MeleeBoundaryType.End),
            "A superseded melee generation illegitimately delivered a late End crossing.");

        // Static fallback when playback position is unavailable: missing clip.
        var missingClipSpec = new MeleeAttackWindowSpec(
            MeleeAttackKind.Base,
            "nonexistent_clip",
            BeginSeconds: 0.1f,
            EndSeconds: 0.2f,
            RecoverySeconds: 0.1f,
            MeleeBladeSocketSet.Primary,
            Radius: 2.6f);
        Require(
            !treeA.TryRequestMeleePlayback(missingClipSpec, out var rejectedGeneration) &&
            rejectedGeneration == 0,
            "A spec referencing a missing clip was accepted instead of using the static fallback.");

        // Spec-derived watchdog: the animation position stalls after Begin
        // and must not be able to suppress its own watchdog closure.
        eventsA.Clear();
        unavailableA.Clear();
        Require(treeA.TryRequestMeleePlayback(baseSpec, out var stalledGeneration),
            "Could not start the melee playback meant to stall for the watchdog fixture.");
        for (var frame = 0; frame < 20 && eventsA.Count < 1; frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }
        Require(eventsA.Count == 1 && eventsA[0].Boundary == MeleeBoundaryType.Begin,
            "Stall fixture did not reach its Begin crossing before freezing.");
        treeA.SetMeleeTimingSpeedScaleForTest(0.0f);
        for (var frame = 0; frame < 60 && unavailableA.Count < 1; frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }
        treeA.SetMeleeTimingSpeedScaleForTest(1.0f);
        Require(
            unavailableA.Count == 1 && unavailableA[0] == stalledGeneration,
            "The spec-derived watchdog did not close a stalled melee generation.");
        Require(eventsA.Count == 1,
            "A watchdog-closed melee generation delivered a late End crossing.");

        mainA.QueueFree();
        mainB.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        Require(!GetTree().Paused, "Melee playback fixture cleanup left the tree paused.");
    }

    private async Task VerifyMeleeSequenceCancellation()
    {
        // Roll during Whirling Blade windup cancels the pending second pass.
        {
            var main = await CreateActiveMainForCancellationTest();
            var player = main.GetNode<PlayerController>("Player");
            player.SetMutation(MutationId.WhirlingBlade);

            Require(player.BeginAttackForDirection(Vector3.Right),
                "Roll-cancel fixture could not start its attack.");
            Require(player.State == PlayerController.PlayerState.AttackWindup,
                "Roll-cancel fixture did not begin in AttackWindup.");
            Require(player.BeginRollForDirection(Vector3.Left), "Roll did not interrupt AttackWindup.");

            for (var frame = 0; frame < 90; frame++)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            }
            Require(player.WhirlSecondPassCount == 0,
                "Rolling during windup did not cancel the pending Whirling Blade second pass.");

            main.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            Require(!GetTree().Paused, "Roll-cancel fixture cleanup left the tree paused.");
        }

        // Hurt during the scheduled whirl delay cancels the pending second pass.
        {
            var main = await CreateActiveMainForCancellationTest();
            var player = main.GetNode<PlayerController>("Player");
            player.SetMutation(MutationId.WhirlingBlade);
            var playerHurtbox = main.GetNode<Hurtbox3D>("Player/Hurtbox");

            Require(player.BeginAttackForDirection(Vector3.Right),
                "Hurt-cancel fixture could not start its attack.");
            for (var frame = 0;
                 frame < 32 && player.State != PlayerController.PlayerState.AttackRecovery;
                 frame++)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            }
            Require(player.State == PlayerController.PlayerState.AttackRecovery,
                "Hurt-cancel fixture did not reach Recovery before the delay fired.");
            Require(
                playerHurtbox.TryReceiveHit(
                    new DamageInfo(5.0f, Faction.Enemy, Vector3.Left, 0.0f, "whirl_cancel_test")),
                "Non-fatal damage during recovery was rejected.");

            for (var frame = 0; frame < 90; frame++)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            }
            Require(player.WhirlSecondPassCount == 0,
                "Hurt during the scheduled delay did not cancel the pending Whirling Blade second pass.");

            main.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            Require(!GetTree().Paused, "Hurt-cancel fixture cleanup left the tree paused.");
        }

        // Death during the scheduled whirl delay cancels the pending second
        // pass: a dead player must never land a posthumous hit.
        {
            var main = await CreateActiveMainForCancellationTest();
            var player = main.GetNode<PlayerController>("Player");
            player.SetMutation(MutationId.WhirlingBlade);
            var playerHurtbox = main.GetNode<Hurtbox3D>("Player/Hurtbox");

            Require(player.BeginAttackForDirection(Vector3.Right),
                "Death-cancel fixture could not start its attack.");
            for (var frame = 0;
                 frame < 32 && player.State != PlayerController.PlayerState.AttackRecovery;
                 frame++)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            }
            Require(player.State == PlayerController.PlayerState.AttackRecovery,
                "Death-cancel fixture did not reach Recovery before the delay fired.");
            Require(
                playerHurtbox.TryReceiveHit(
                    new DamageInfo(999.0f, Faction.Enemy, Vector3.Left, 0.0f, "whirl_death_test")),
                "Fatal damage during recovery was rejected.");
            Require(player.State == PlayerController.PlayerState.Dead,
                "Fatal damage during recovery did not enter the Dead state.");

            for (var frame = 0; frame < 90; frame++)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            }
            Require(player.WhirlSecondPassCount == 0,
                "Death during the scheduled delay did not cancel the pending Whirling Blade second pass.");

            main.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            Require(!GetTree().Paused, "Death-cancel fixture cleanup left the tree paused.");
        }

        // A mutation change mid-sequence cancels the pending second pass and
        // does not leave the player stuck in a ghost AttackWindup.
        {
            var main = await CreateActiveMainForCancellationTest();
            var player = main.GetNode<PlayerController>("Player");
            player.SetMutation(MutationId.WhirlingBlade);

            Require(player.BeginAttackForDirection(Vector3.Right),
                "Mutation-cancel fixture could not start its attack.");
            for (var frame = 0; frame < 5; frame++)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            }
            player.SetMutation(MutationId.Piercing);
            Require(player.State == PlayerController.PlayerState.Move,
                "A mid-windup mutation change left the player stuck instead of returning to Move.");

            for (var frame = 0; frame < 90; frame++)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            }
            Require(player.WhirlSecondPassCount == 0,
                "A mid-sequence mutation change did not cancel the pending Whirling Blade second pass.");
            Require(player.State == PlayerController.PlayerState.Move,
                "The cancelled sequence resumed on its own after the mutation change.");

            main.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            Require(!GetTree().Paused, "Mutation-cancel fixture cleanup left the tree paused.");
        }

        // A new attack owns its own generation and second pass independently
        // of the previous, already-completed one.
        {
            var main = await CreateActiveMainForCancellationTest();
            var player = main.GetNode<PlayerController>("Player");
            player.SetMutation(MutationId.WhirlingBlade);

            Require(player.BeginAttackForDirection(Vector3.Right),
                "New-attack fixture could not start its first attack.");
            for (var frame = 0; frame < 55; frame++)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            }
            Require(player.State == PlayerController.PlayerState.Move,
                "New-attack fixture did not return to Move before the second attack.");
            Require(player.WhirlSecondPassCount == 1,
                "New-attack fixture's first attack did not complete its own second pass first.");

            Require(player.BeginAttackForDirection(Vector3.Right), "The second attack could not start.");
            for (var frame = 0; frame < 90; frame++)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            }
            Require(player.WhirlSecondPassCount == 2,
                "A new attack did not schedule and complete its own independent second pass.");

            main.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            Require(!GetTree().Paused, "New-attack fixture cleanup left the tree paused.");
        }

        // Scene exit mid-sequence does not throw and unsubscribes cleanly.
        {
            var main = await CreateActiveMainForCancellationTest();
            var player = main.GetNode<PlayerController>("Player");
            player.SetMutation(MutationId.WhirlingBlade);
            Require(player.BeginAttackForDirection(Vector3.Right),
                "Scene-exit fixture could not start its attack.");
            for (var frame = 0; frame < 5; frame++)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            }

            main.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            for (var frame = 0; frame < 10; frame++)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            }
            Require(!GetTree().Paused, "Scene-exit fixture cleanup left the tree paused.");
        }
    }

    private async Task<Node3D> CreateActiveMainForCancellationTest()
    {
        var main = GD.Load<PackedScene>("res://scenes/Main.tscn").Instantiate<Node3D>();
        AddChild(main);
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        var controller = main.GetNode<RunController>("RunController");
        main.GetNode<EncounterController>("EncounterController").ProcessMode = ProcessModeEnum.Disabled;
        controller.RequestStart();
        controller.ResolvePendingForFrame(Engine.GetPhysicsFrames() + 1);
        return main;
    }

    private async Task VerifyHitStopQueueingAndFreeze()
    {
        var controller = new RunController { ValidateOnReady = false };
        AddChild(controller);
        controller.RequestStart();
        controller.ResolvePendingForFrame(Engine.GetPhysicsFrames() + 1);
        Require(controller.CurrentPhase == RunPhase.ActI, "Hit-stop fixture did not reach ActI.");

        var clock = 100.0;
        controller.MonotonicSecondsProvider = () => clock;

        // Pause begins after physics: queuing a hit-stop must not pause the
        // same tick it was requested on.
        controller.RequestHitStop(0.1);
        Require(!GetTree().Paused, "Hit-stop paused the tree on the same tick it was requested.");
        for (var frame = 0; frame < 5 && !controller.ActivePauseReasons.HasFlag(PauseReason.HitStop); frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }
        Require(GetTree().Paused && controller.ActivePauseReasons.HasFlag(PauseReason.HitStop),
            "Hit-stop did not apply on a physics tick after it was requested.");

        // Overlap extends the deadline; it does not restart or stack.
        clock = 100.05;
        controller.RequestHitStop(0.2);
        for (var frame = 0; frame < 5; frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }
        clock = 100.15; // past the original 100.1 deadline, before the extended 100.25 one
        for (var frame = 0; frame < 3; frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }
        Require(controller.ActivePauseReasons.HasFlag(PauseReason.HitStop),
            "An overlapping hit-stop request did not extend the deadline past the original duration.");

        // Expiry clears only HitStop; other reasons survive.
        controller.SetPauseReason(PauseReason.Manual, true);
        clock = 100.3; // past the extended 100.25 deadline
        for (var frame = 0; frame < 5 && controller.ActivePauseReasons.HasFlag(PauseReason.HitStop); frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }
        Require(
            !controller.ActivePauseReasons.HasFlag(PauseReason.HitStop) &&
            controller.ActivePauseReasons.HasFlag(PauseReason.Manual) &&
            GetTree().Paused,
            "Hit-stop expiry cleared an unrelated pause reason, or failed to clear itself.");
        controller.SetPauseReason(PauseReason.Manual, false);
        Require(!GetTree().Paused, "Clearing the last reason after hit-stop expiry left the tree paused.");

        // A terminal transition while hit-stop is active clears it along with
        // every other run-owned pause reason, so the next run starts unpaused.
        controller.RequestHitStop(5.0);
        for (var frame = 0; frame < 5 && !controller.ActivePauseReasons.HasFlag(PauseReason.HitStop); frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }
        Require(controller.ActivePauseReasons.HasFlag(PauseReason.HitStop),
            "Terminal-cleanup fixture could not arm a long hit-stop.");
        controller.RequestPlayerDefeated();
        controller.ResolvePendingForFrame(Engine.GetPhysicsFrames() + 1);
        Require(controller.CurrentPhase == RunPhase.Defeat,
            "Terminal-cleanup fixture did not reach Defeat.");
        Require(
            controller.ActivePauseReasons == PauseReason.None && !GetTree().Paused,
            "A terminal transition during hit-stop left the tree paused.");

        controller.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        Require(!GetTree().Paused, "Hit-stop fixture cleanup left the tree paused.");
    }

    private async Task VerifyCameraAdvancesDuringFreeze()
    {
        var fixture = new Node3D();
        var target = new Node3D { Name = "Target" };
        var camera = new CameraRig3D { Name = "Camera", TargetPath = new NodePath("../Target") };
        fixture.AddChild(target);
        fixture.AddChild(camera);
        AddChild(fixture);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        var clock = 0.0;
        camera.MonotonicSecondsProvider = () => clock;
        camera.RequestImpact(Vector3.Right, 1.0f, 0.2f);

        GetTree().Paused = true;
        var positions = new List<Vector3>();
        for (var frame = 0; frame < 5; frame++)
        {
            clock += 0.02;
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            positions.Add(camera.GlobalPosition);
        }
        GetTree().Paused = false;

        Require(
            positions.Count >= 2 && !positions[0].IsEqualApprox(positions[^1]),
            "Camera impact offset did not advance while the tree was paused.");

        // Monotonic expiry: past the deadline the impulse contributes nothing.
        clock += 10.0;
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        var settled = camera.GlobalPosition;
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        Require(camera.GlobalPosition.IsEqualApprox(settled),
            "Camera impact did not expire against the monotonic clock.");

        // Zero direction produces no directional offset (noise-only path).
        camera.RequestImpact(Vector3.Zero, 1.0f, 0.5f);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        Require(camera.GlobalPosition.IsEqualApprox(settled),
            "A zero-direction impact request produced a directional camera offset.");

        fixture.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        Require(!GetTree().Paused, "Camera-freeze fixture cleanup left the tree paused.");
    }

    private async Task VerifySameTickHitBatching()
    {
        var main = GD.Load<PackedScene>("res://scenes/Main.tscn").Instantiate<Node3D>();
        AddChild(main);
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        var controller = main.GetNode<RunController>("RunController");
        main.GetNode<EncounterController>("EncounterController").ProcessMode = ProcessModeEnum.Disabled;
        controller.RequestStart();
        controller.ResolvePendingForFrame(Engine.GetPhysicsFrames() + 1);

        var presentation = main.GetNode<PresentationDirector>("PresentationDirector");
        var hitbox = main.GetNode<Hitbox3D>("Player/AttackHitbox");
        var cueCountBefore = presentation.CueCount;

        // Two targets accepted within the same physics tick.
        hitbox.EmitSignal(Hitbox3D.SignalName.HitConfirmed, "test_tag_a", new Vector3(1.0f, 0.0f, 0.0f));
        hitbox.EmitSignal(Hitbox3D.SignalName.HitConfirmed, "test_tag_b", new Vector3(-1.0f, 0.0f, 0.0f));
        Require(presentation.CueCount == cueCountBefore,
            "The hit-confirm cue fired before the physics-tick boundary flush.");
        Require(!GetTree().Paused, "Hit-stop paused the tree before the batching flush occurred.");

        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        Require(presentation.CueCount == cueCountBefore + 1,
            "Two same-tick hits produced more than one batched audio cue.");

        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        Require(GetTree().Paused && controller.ActivePauseReasons.HasFlag(PauseReason.HitStop),
            "Two same-tick hits did not produce exactly one queued hit-stop request.");

        // A hit on a later tick is its own batch, not folded into the previous
        // one: batching coalesces within a tick, it does not swallow new hits.
        controller.SetPauseReason(PauseReason.HitStop, false);
        var cueCountAfterFirstBatch = presentation.CueCount;
        hitbox.EmitSignal(Hitbox3D.SignalName.HitConfirmed, "test_tag_c", new Vector3(2.0f, 0.0f, 0.0f));
        for (var frame = 0; frame < 4 && presentation.CueCount == cueCountAfterFirstBatch; frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }
        Require(presentation.CueCount == cueCountAfterFirstBatch + 1,
            "A hit on a later physics tick did not produce its own separate feedback batch.");

        main.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        Require(!GetTree().Paused, "Same-tick batching fixture cleanup left the tree paused.");
    }

    private async Task VerifyBladeSweep()
    {
        const uint sweepLayer = 64;
        var damage = new DamageInfo(10.0f, Faction.Player, Vector3.Right, 0.0f, "sweep_test");

        // Geometry, base/middle/tip contact: three targets, each reachable
        // only by the capsule tracing that specific point's own motion
        // between the previous and current physics sample.
        {
            var hitbox = new Hitbox3D { CollisionMask = sweepLayer };
            AddChild(hitbox);
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);

            var (baseTarget, baseHealth, _) =
                await CreateSweepTarget(new Vector3(-2.0f, 0.0f, 1.0f), 0.3f, sweepLayer);
            var (midTarget, midHealth, _) =
                await CreateSweepTarget(new Vector3(0.0f, 0.0f, 1.0f), 0.3f, sweepLayer);
            var (tipTarget, tipHealth, _) =
                await CreateSweepTarget(new Vector3(2.0f, 0.0f, 1.0f), 0.3f, sweepLayer);

            hitbox.ActivateSweep(damage);
            var accepted = hitbox.SweepSegment(
                previousBase: new Vector3(-2.0f, 0.0f, -1.0f),
                previousTip: new Vector3(2.0f, 0.0f, -1.0f),
                currentBase: new Vector3(-2.0f, 0.0f, 1.0f),
                currentTip: new Vector3(2.0f, 0.0f, 1.0f),
                radius: 0.25f);

            Require(accepted == 3, $"Base/middle/tip sweep did not hit all three targets ({accepted}).");
            Require(baseHealth.CurrentHealth < baseHealth.MaxHealth,
                "The base-motion capsule missed the base-side target.");
            Require(midHealth.CurrentHealth < midHealth.MaxHealth,
                "The middle-motion capsule missed the blade-midpoint target.");
            Require(tipHealth.CurrentHealth < tipHealth.MaxHealth,
                "The tip-motion capsule missed the tip-side target.");
            Require(hitbox.SuccessfulHitCount == 3,
                "SuccessfulHitCount did not match the three accepted targets.");

            baseTarget.QueueFree();
            midTarget.QueueFree();
            tipTarget.QueueFree();
            hitbox.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        // Boundary contact and arbitrary 3D movement: a diagonal segment,
        // one target just inside the radius (hit) and one just outside (miss).
        {
            var hitbox = new Hitbox3D { CollisionMask = sweepLayer };
            AddChild(hitbox);
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);

            var previous = new Vector3(-1.0f, -1.0f, -1.0f);
            var current = new Vector3(1.0f, 1.5f, 2.0f);
            var midpoint = (previous + current) * 0.5f;
            var (insideTarget, insideHealth, _) =
                await CreateSweepTarget(midpoint + new Vector3(0.2f, 0.0f, 0.0f), 0.05f, sweepLayer);
            var (outsideTarget, outsideHealth, _) =
                await CreateSweepTarget(midpoint + new Vector3(0.55f, 0.0f, 0.0f), 0.05f, sweepLayer);

            hitbox.ActivateSweep(damage);
            hitbox.SweepSegment(previous, previous, current, current, radius: 0.3f);

            Require(insideHealth.CurrentHealth < insideHealth.MaxHealth,
                "A target inside the swept capsule radius was missed on a diagonal 3D segment.");
            Require(Mathf.IsEqualApprox(outsideHealth.CurrentHealth, outsideHealth.MaxHealth),
                "A target outside the swept capsule radius was incorrectly hit.");

            insideTarget.QueueFree();
            outsideTarget.QueueFree();
            hitbox.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        // Zero-length blade and zero frame movement still query a minimum
        // capsule so a stationary, degenerate segment remains testable.
        {
            var hitbox = new Hitbox3D { CollisionMask = sweepLayer };
            AddChild(hitbox);
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);

            var stationary = new Vector3(3.0f, 0.0f, 3.0f);
            var (target, health, _) = await CreateSweepTarget(stationary, 0.1f, sweepLayer);

            hitbox.ActivateSweep(damage);
            var accepted = hitbox.SweepSegment(stationary, stationary, stationary, stationary, radius: 0.2f);

            Require(accepted == 1,
                $"A zero-length, zero-movement segment did not query a valid degenerate capsule ({accepted}).");
            Require(health.CurrentHealth < health.MaxHealth,
                "A fully stationary, zero-length blade segment missed a target at its own position.");

            target.QueueFree();
            hitbox.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        // Mask filtering: a target on a layer outside CollisionMask is invisible.
        {
            var hitbox = new Hitbox3D { CollisionMask = sweepLayer };
            AddChild(hitbox);
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);

            var (target, health, _) = await CreateSweepTarget(new Vector3(0.0f, 0.0f, 5.0f), 0.3f, 128);

            hitbox.ActivateSweep(damage);
            var accepted = hitbox.SweepSegment(
                new Vector3(0.0f, 0.0f, 4.8f),
                new Vector3(0.0f, 0.0f, 4.8f),
                new Vector3(0.0f, 0.0f, 5.0f),
                new Vector3(0.0f, 0.0f, 5.0f),
                radius: 0.3f);

            Require(accepted == 0, "A target outside the hitbox's CollisionMask was incorrectly hit.");
            Require(Mathf.IsEqualApprox(health.CurrentHealth, health.MaxHealth),
                "A target outside the hitbox's CollisionMask took damage.");

            target.QueueFree();
            hitbox.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        // Deduplication across multiple sweep calls in one activation, plus
        // rejection of invulnerable, friendly-faction, and dead targets.
        {
            var hitbox = new Hitbox3D { CollisionMask = sweepLayer };
            AddChild(hitbox);
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            var signalCount = 0;
            hitbox.HitConfirmed += (_, _) => signalCount++;

            var position = new Vector3(6.0f, 0.0f, 0.0f);
            var (target, health, _) = await CreateSweepTarget(position, 0.3f, sweepLayer);

            hitbox.ActivateSweep(damage);
            var firstPass = hitbox.SweepSegment(position, position, position, position, radius: 0.5f);
            var secondPass = hitbox.SweepSegment(position, position, position, position, radius: 0.5f);

            Require(firstPass == 1,
                $"The first sweep pass did not accept exactly one hit, deduplicating across its own three " +
                $"capsules aimed at the same point ({firstPass}).");
            Require(secondPass == 0,
                $"A repeated sweep pass within the same activation hit an already-hit target ({secondPass}).");
            Require(hitbox.SuccessfulHitCount == 1, "Deduplication allowed more than one accepted hit per activation.");
            Require(signalCount == 1, $"HitConfirmed fired more than once for one accepted target ({signalCount}).");
            Require(Mathf.IsEqualApprox(health.CurrentHealth, health.MaxHealth - 10.0f),
                "Deduplicated sweep hits applied damage more than once.");

            target.QueueFree();
            hitbox.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        // Rejection: invulnerable, friendly faction, and dead targets are
        // geometrically inside the capsule but must not be accepted.
        {
            var hitbox = new Hitbox3D { CollisionMask = sweepLayer };
            AddChild(hitbox);
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);

            var invulnerablePosition = new Vector3(8.0f, 0.0f, 0.0f);
            var (invulnerableTarget, invulnerableHealth, invulnerableHurtbox) =
                await CreateSweepTarget(invulnerablePosition, 0.3f, sweepLayer);
            invulnerableHurtbox.IsInvulnerable = true;

            var friendlyPosition = new Vector3(9.0f, 0.0f, 0.0f);
            var (friendlyTarget, friendlyHealth, friendlyHurtbox) =
                await CreateSweepTarget(friendlyPosition, 0.3f, sweepLayer);
            friendlyHurtbox.Faction = Faction.Player;

            var deadPosition = new Vector3(10.0f, 0.0f, 0.0f);
            var (deadTarget, deadHealth, _) = await CreateSweepTarget(deadPosition, 0.3f, sweepLayer);
            deadHealth.ApplyDamage(9999.0f);

            hitbox.ActivateSweep(damage);
            var invulnerableAccepted = hitbox.SweepSegment(
                invulnerablePosition, invulnerablePosition, invulnerablePosition, invulnerablePosition, 0.5f);
            var friendlyAccepted = hitbox.SweepSegment(
                friendlyPosition, friendlyPosition, friendlyPosition, friendlyPosition, 0.5f);
            var deadAccepted = hitbox.SweepSegment(deadPosition, deadPosition, deadPosition, deadPosition, 0.5f);

            Require(invulnerableAccepted == 0, "An invulnerable target was accepted by the sweep resolver.");
            Require(friendlyAccepted == 0, "A friendly-faction target was accepted by the sweep resolver.");
            Require(deadAccepted == 0, "A dead target was accepted by the sweep resolver.");
            Require(hitbox.SuccessfulHitCount == 0, "A rejected target incremented SuccessfulHitCount.");
            Require(Mathf.IsEqualApprox(invulnerableHealth.CurrentHealth, invulnerableHealth.MaxHealth) &&
                Mathf.IsEqualApprox(friendlyHealth.CurrentHealth, friendlyHealth.MaxHealth),
                "A rejected target still took damage.");

            invulnerableTarget.QueueFree();
            friendlyTarget.QueueFree();
            deadTarget.QueueFree();
            hitbox.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        // Non-Hurtbox collision results are ignored without error.
        {
            var hitbox = new Hitbox3D { CollisionMask = sweepLayer };
            AddChild(hitbox);
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);

            var plainArea = new Area3D
            {
                Position = new Vector3(12.0f, 0.0f, 0.0f),
                CollisionLayer = sweepLayer,
                CollisionMask = 0,
                Monitoring = false,
            };
            plainArea.AddChild(new CollisionShape3D { Shape = new SphereShape3D { Radius = 0.3f } });
            AddChild(plainArea);
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);

            hitbox.ActivateSweep(damage);
            var accepted = hitbox.SweepSegment(
                plainArea.Position, plainArea.Position, plainArea.Position, plainArea.Position, radius: 0.5f);

            Require(accepted == 0, "A non-Hurtbox collision result was incorrectly accepted as a hit.");

            plainArea.QueueFree();
            hitbox.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        // End boundary sweeps the final segment: a target reachable only by
        // the closing call (made while still active, before Deactivate) is
        // still hit, and a query after Deactivate no longer hits anything.
        {
            var hitbox = new Hitbox3D { CollisionMask = sweepLayer };
            AddChild(hitbox);
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);

            var finalTargetPosition = new Vector3(14.0f, 0.0f, 2.0f);
            var (finalTarget, finalHealth, _) =
                await CreateSweepTarget(finalTargetPosition, 0.3f, sweepLayer);
            var (postDeactivateTarget, postDeactivateHealth, _) =
                await CreateSweepTarget(new Vector3(20.0f, 0.0f, 0.0f), 0.3f, sweepLayer);

            hitbox.ActivateSweep(damage);
            var midFlight = hitbox.SweepSegment(
                new Vector3(14.0f, 0.0f, -2.0f),
                new Vector3(14.0f, 0.0f, -2.0f),
                new Vector3(14.0f, 0.0f, 0.0f),
                new Vector3(14.0f, 0.0f, 0.0f),
                radius: 0.25f);
            Require(midFlight == 0,
                "An earlier in-flight sample unexpectedly reached the final-segment target.");

            var finalSegment = hitbox.SweepSegment(
                new Vector3(14.0f, 0.0f, 0.0f),
                new Vector3(14.0f, 0.0f, 0.0f),
                finalTargetPosition,
                finalTargetPosition,
                radius: 0.25f);
            Require(finalSegment == 1,
                $"The End boundary's closing sweep did not reach the final-segment target ({finalSegment}).");
            Require(finalHealth.CurrentHealth < finalHealth.MaxHealth,
                "The final segment swept at the End boundary missed its target.");

            hitbox.Deactivate();
            var afterDeactivate = hitbox.SweepSegment(
                postDeactivateTarget.Position, postDeactivateTarget.Position,
                postDeactivateTarget.Position, postDeactivateTarget.Position,
                radius: 0.5f);
            Require(afterDeactivate == 0, "A sweep query after Deactivate() still returned accepted hits.");
            Require(Mathf.IsEqualApprox(postDeactivateHealth.CurrentHealth, postDeactivateHealth.MaxHealth),
                "A sweep query after Deactivate() still applied damage.");

            finalTarget.QueueFree();
            postDeactivateTarget.QueueFree();
            hitbox.QueueFree();
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    private async Task<(Node3D Target, HealthComponent Health, Hurtbox3D Hurtbox)> CreateSweepTarget(
        Vector3 position, float shapeRadius, uint collisionLayer)
    {
        var target = new Node3D { Position = position };
        var health = new HealthComponent { Name = "Health", MaxHealth = 100.0f };
        var hurtbox = new Hurtbox3D
        {
            Name = "Hurtbox",
            Faction = Faction.Enemy,
            Monitoring = false,
            CollisionLayer = collisionLayer,
            CollisionMask = 0,
        };
        var shape = new CollisionShape3D { Shape = new SphereShape3D { Radius = shapeRadius } };
        target.AddChild(health);
        hurtbox.AddChild(shape);
        target.AddChild(hurtbox);
        AddChild(target);
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        return (target, health, hurtbox);
    }

    private static void KillLivingEnemies(Node3D container)
    {
        foreach (var enemy in container.GetChildren().OfType<EnemyBase>().ToArray())
        {
            enemy.Health.ApplyDamage(9999.0f);
        }
    }

    private static IEnumerable<T> DescendantsOfType<T>(Node parent) where T : Node
    {
        foreach (var child in parent.GetChildren())
        {
            if (child is T typedChild)
            {
                yield return typedChild;
            }
            foreach (var descendant in DescendantsOfType<T>(child))
            {
                yield return descendant;
            }
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}
