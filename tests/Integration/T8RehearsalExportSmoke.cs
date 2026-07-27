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

public partial class T8RehearsalExportSmoke : Node
{
    private const int VictoryRuns = 3;
    private const int DefeatRuns = 3;
    private static int _completedRuns;

    public override async void _Ready()
    {
        if (!Array.Exists(OS.GetCmdlineUserArgs(), value => value == "--t8-rehearsal-smoke"))
        {
            return;
        }

        ProcessMode = ProcessModeEnum.Always;
        try
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            await RunRehearsal();
        }
        catch (Exception exception)
        {
            _completedRuns = 0;
            GetTree().Paused = false;
            GD.PushError($"T8_REHEARSAL_FAIL: {exception.Message}");
            GetTree().Quit(1);
        }
    }

    private async Task RunRehearsal()
    {
        var controller = GetNode<RunController>("../RunController");
        var player = GetNode<PlayerController>("../Player");

        Require(controller.CurrentPhase == RunPhase.Title, "A rehearsed restart did not return to Title.");
        Require(player.SelectedMutation == MutationId.None, "A rehearsed restart retained its mutation.");
        Require(!GetTree().Paused, "A rehearsed restart retained a pause reason.");
        Require(GetNode<NavigationRegion3D>("../PhaseI").Enabled, "A rehearsed restart did not restore ACT I navigation.");
        Require(!GetNode<NavigationRegion3D>("../PhaseBoss").Enabled, "A rehearsed restart retained boss navigation.");

        if (_completedRuns == VictoryRuns + DefeatRuns)
        {
            _completedRuns = 0;
            GD.Print($"T8_REHEARSAL_PASS victories={VictoryRuns} defeats={DefeatRuns} clean_restarts={VictoryRuns + DefeatRuns}");
            GetTree().Quit(0);
            return;
        }

        if (_completedRuns < VictoryRuns)
        {
            await RunVictory(controller);
        }
        else
        {
            await RunDefeat(controller);
        }

        _completedRuns++;
        controller.RequestRestart();
    }

    private async Task RunVictory(RunController controller)
    {
        var encounter = GetNode<EncounterController>("../EncounterController");
        var enemies = GetNode<Node3D>("../EnemyContainer");
        GetNode<Hurtbox3D>("../Player/Hurtbox").IsInvulnerable = true;

        controller.RequestStart();
        await WaitFor(() => controller.CurrentPhase == RunPhase.ActI, 10, "Victory rehearsal did not enter ACT I.");
        await WaitFor(() => encounter.LivingEnemyCount == 1, 90, "Victory rehearsal did not spawn its first wave.");
        KillLivingEnemies(enemies);
        await WaitFor(() => encounter.LivingEnemyCount == 2, 150, "Victory rehearsal did not spawn its teaching wave.");
        KillLivingEnemies(enemies);
        await WaitFor(() => controller.CurrentPhase == RunPhase.Mutation1, 45, "Victory rehearsal did not reach mutation selection.");

        var mutationUi = GetNode<MutationSelectUI>("../HUD/MutationOverlay");
        Require(mutationUi.Visible, "Victory rehearsal reached a hidden mutation selection.");
        mutationUi.ConfirmSelection(_completedRuns % 3);
        await WaitFor(
            () => controller.CurrentPhase == RunPhase.MutationPractice,
            180,
            "Victory rehearsal did not complete the arena transition.");

        await WaitFor(() => encounter.LivingEnemyCount == 2, 90, "Victory rehearsal did not spawn mutation practice.");
        KillLivingEnemies(enemies);
        await WaitFor(() => controller.CurrentPhase == RunPhase.MiniBoss, 45, "Victory rehearsal did not reach the mini boss.");
        await WaitFor(() => encounter.LivingEnemyCount == 1, 90, "Victory rehearsal did not spawn the mini boss.");

        var boss = enemies.GetChildren().OfType<MiniBoss>().SingleOrDefault()
            ?? throw new InvalidOperationException("Victory rehearsal did not instantiate MiniBoss.");
        boss.Health.ApplyDamage(9999.0f);
        await WaitFor(() => controller.CurrentPhase == RunPhase.Results, 45, "Victory rehearsal did not reach Results.");
    }

    private async Task RunDefeat(RunController controller)
    {
        controller.RequestStart();
        await WaitFor(() => controller.CurrentPhase == RunPhase.ActI, 10, "Defeat rehearsal did not enter ACT I.");

        var health = GetNode<HealthComponent>("../Player/Health");
        Require(health.ApplyDamage(9999.0f), "Defeat rehearsal could not apply fatal player damage.");
        await WaitFor(() => controller.CurrentPhase == RunPhase.Results, 45, "Defeat rehearsal did not reach Results.");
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

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}
