using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using ShiftingArena.Actors.Player;
using ShiftingArena.Combat;
using ShiftingArena.Encounters;
using ShiftingArena.Enemies;
using ShiftingArena.Run;
using ShiftingArena.Ui;

namespace ShiftingArena.Tests.Integration;

public partial class T5ArenaExportSmoke : Node
{
    private static int _fullLoopReloadGeneration;
    private static int _failureReloadGeneration;

    public override async void _Ready()
    {
        var args = OS.GetCmdlineUserArgs();
        var runFullLoop = Array.Exists(args, value => value == "--t5-full-loop-smoke");
        var runFailureRecovery = Array.Exists(args, value => value == "--t5-navigation-failure-smoke");
        if (!runFullLoop && !runFailureRecovery)
        {
            return;
        }

        ProcessMode = ProcessModeEnum.Always;
        try
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            if (runFullLoop)
            {
                await RunFullLoop();
            }
            else
            {
                await RunNavigationFailureRecovery();
            }
        }
        catch (Exception exception)
        {
            _fullLoopReloadGeneration = 0;
            _failureReloadGeneration = 0;
            GetTree().Paused = false;
            GD.PushError($"T5_ARENA_FAIL: {exception.Message}");
            GetTree().Quit(1);
        }
    }

    private async Task RunFullLoop()
    {
        var controller = GetNode<RunController>("../RunController");
        var player = GetNode<PlayerController>("../Player");
        if (_fullLoopReloadGeneration == 1)
        {
            Require(controller.CurrentPhase == RunPhase.Title, "A restarted full loop did not return to Title.");
            Require(player.SelectedMutation == MutationId.None, "A restarted full loop retained its mutation.");
            Require(!GetTree().Paused, "A restarted full loop remained paused.");
            Require(GetNode<NavigationRegion3D>("../PhaseI").Enabled, "Restart did not restore the ACT I nav region.");
            Require(!GetNode<NavigationRegion3D>("../PhaseBoss").Enabled, "Restart retained the boss nav region.");

            _fullLoopReloadGeneration = 0;
            GD.Print("T5_FULL_LOOP_PASS");
            GetTree().Quit(0);
            return;
        }

        GetNode<Hurtbox3D>("../Player/Hurtbox").IsInvulnerable = true;
        var encounter = GetNode<EncounterController>("../EncounterController");
        var enemies = GetNode<Node3D>("../EnemyContainer");

        controller.RequestStart();
        await WaitFor(() => controller.CurrentPhase == RunPhase.ActI, 10, "Title did not advance to ACT I.");
        await WaitFor(() => encounter.LivingEnemyCount == 1, 60, "ACT I first wave did not spawn.");
        KillLivingEnemies(enemies);
        await WaitFor(() => encounter.LivingEnemyCount == 2, 120, "ACT I teaching wave did not spawn.");
        KillLivingEnemies(enemies);
        await WaitFor(
            () => controller.CurrentPhase == RunPhase.Mutation1,
            30,
            "ACT I did not advance to mutation selection.");

        var mutationUi = GetNode<MutationSelectUI>("../HUD/MutationOverlay");
        Require(mutationUi.Visible, "Mutation selection was not visible in the exported full loop.");
        mutationUi.ConfirmSelection(0);
        await WaitFor(
            () => controller.CurrentPhase == RunPhase.MutationPractice,
            150,
            "The real arena transition did not become navigation-ready.");

        var phaseI = GetNode<NavigationRegion3D>("../PhaseI");
        var phaseBoss = GetNode<NavigationRegion3D>("../PhaseBoss");
        var pillars = GetNode<Node3D>("../PhaseGeometry/BossPillars");
        var safePad = GetNode<Node3D>("../SafePad");
        Require(!phaseI.Enabled && phaseBoss.Enabled, "Arena transition did not switch navigation regions.");
        Require(pillars.Visible, "Arena transition did not activate the boss geometry.");
        Require(
            PlanarDistance(player.GlobalPosition, safePad.GlobalPosition) <= 0.25f,
            "Arena transition did not relocate the player to the safe pad.");

        await WaitFor(() => encounter.LivingEnemyCount == 2, 60, "Mutation practice did not spawn two enemies.");
        KillLivingEnemies(enemies);
        await WaitFor(
            () => controller.CurrentPhase == RunPhase.MiniBoss,
            30,
            "Mutation practice did not advance to the mini boss.");
        await WaitFor(() => encounter.LivingEnemyCount == 1, 60, "The mini boss did not spawn.");

        var boss = enemies.GetChildren().OfType<MiniBoss>().SingleOrDefault()
            ?? throw new InvalidOperationException("The boss encounter did not instantiate MiniBoss.");
        boss.Health.ApplyDamage(9999.0f);
        await WaitFor(
            () => controller.CurrentPhase == RunPhase.Results,
            30,
            "Boss defeat did not advance through Victory to Results.");

        _fullLoopReloadGeneration = 1;
        controller.RequestRestart();
    }

    private async Task RunNavigationFailureRecovery()
    {
        var controller = GetNode<RunController>("../RunController");
        var player = GetNode<PlayerController>("../Player");
        if (_failureReloadGeneration == 1)
        {
            Require(controller.CurrentPhase == RunPhase.Title, "Failed-run restart did not return to Title.");
            Require(controller.CurrentFailure == RunFailureCode.None, "Failed-run restart retained its error code.");
            Require(player.SelectedMutation == MutationId.None, "Failed-run restart retained its mutation.");
            Require(!GetTree().Paused, "Failed-run restart remained paused.");

            _failureReloadGeneration = 0;
            GD.Print("T5_NAVIGATION_FAILURE_RECOVERY_PASS");
            GetTree().Quit(0);
            return;
        }

        controller.LogFailures = false;
        GetNode<EncounterController>("../EncounterController").ProcessMode = ProcessModeEnum.Disabled;
        GetNode<Node3D>("../EnemySpawns/SpawnA").GlobalPosition = new Vector3(100.0f, 0.75f, 100.0f);

        controller.RequestStart();
        await WaitFor(() => controller.CurrentPhase == RunPhase.ActI, 10, "Failure fixture did not enter ACT I.");
        controller.RequestActCleared();
        await WaitFor(
            () => controller.CurrentPhase == RunPhase.Mutation1,
            10,
            "Failure fixture did not enter mutation selection.");
        GetNode<MutationSelectUI>("../HUD/MutationOverlay").ConfirmSelection(0);
        await WaitFor(
            () => controller.CurrentPhase == RunPhase.TransitionII,
            10,
            "Failure fixture did not begin the arena transition.");

        var health = GetNode<HealthComponent>("../Player/Health");
        var healthBeforeTimeout = health.CurrentHealth;
        await WaitFor(
            () => controller.CurrentPhase == RunPhase.Failed,
            130,
            "Invalid navigation did not fail closed within the two-second deadline.");

        Require(
            controller.CurrentFailure == RunFailureCode.NavigationTimeout,
            "Invalid navigation produced the wrong stable failure code.");
        Require(!controller.IsGameplayActive, "Gameplay remained active after the navigation failure.");
        Require(GetTree().Paused, "Navigation failure did not pause the scene tree.");
        Require(
            Mathf.IsEqualApprox(health.CurrentHealth, healthBeforeTimeout),
            "Combat damage continued during the failed transition.");
        Require(!GetNode<NavigationRegion3D>("../PhaseI").Enabled, "Failure rolled navigation back to ACT I.");
        Require(GetNode<NavigationRegion3D>("../PhaseBoss").Enabled, "Failure disabled the selected boss topology.");
        Require(GetNode<Control>("../HUD/FailureOverlay").Visible, "Failure overlay was not visible.");

        _failureReloadGeneration = 1;
        controller.RequestRestart();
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

    private static void KillLivingEnemies(Node3D container)
    {
        foreach (var enemy in container.GetChildren().OfType<EnemyBase>().ToArray())
        {
            enemy.Health.ApplyDamage(9999.0f);
        }
    }

    private static float PlanarDistance(Vector3 a, Vector3 b)
    {
        return new Vector2(a.X - b.X, a.Z - b.Z).Length();
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}
