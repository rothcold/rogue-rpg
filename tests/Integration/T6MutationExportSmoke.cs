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

public partial class T6MutationExportSmoke : Node
{
    private static int _mutationIndex;

    public override async void _Ready()
    {
        if (!Array.Exists(OS.GetCmdlineUserArgs(), value => value == "--t6-mutations-smoke"))
        {
            return;
        }

        ProcessMode = ProcessModeEnum.Always;
        try
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            await VerifyMutationInExport(_mutationIndex);

            _mutationIndex++;
            if (_mutationIndex >= 3)
            {
                _mutationIndex = 0;
                GD.Print("T6_MUTATIONS_PASS");
                GetTree().Quit(0);
                return;
            }

            GetTree().Paused = false;
            var reloadError = GetTree().ReloadCurrentScene();
            if (reloadError != Error.Ok)
            {
                throw new InvalidOperationException($"Could not reload mutation fixture: {reloadError}.");
            }
        }
        catch (Exception exception)
        {
            _mutationIndex = 0;
            GetTree().Paused = false;
            GD.PushError($"T6_MUTATIONS_FAIL: {exception.Message}");
            GetTree().Quit(1);
        }
    }

    private async Task VerifyMutationInExport(int mutationIndex)
    {
        var controller = GetNode<RunController>("../RunController");
        var player = GetNode<PlayerController>("../Player");
        Require(player.SelectedMutation == MutationId.None, "A reloaded run retained its selected mutation.");
        GetNode<EncounterController>("../EncounterController").ProcessMode = ProcessModeEnum.Disabled;

        controller.RequestStart();
        await WaitFor(() => controller.CurrentPhase == RunPhase.ActI, 10, "Mutation fixture did not enter ACT I.");
        controller.RequestActCleared();
        await WaitFor(
            () => controller.CurrentPhase == RunPhase.Mutation1,
            10,
            "Mutation fixture did not enter mutation selection.");
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);

        var mutationUi = GetNode<MutationSelectUI>("../HUD/MutationOverlay");
        Require(mutationUi.Visible, "Mutation overlay was hidden in the exported build.");
        var cardNames = Enumerable.Range(0, 3)
            .Select(index => mutationUi.GetNode<Label>($"Card{index}/Name").Text)
            .ToArray();
        Require(cardNames.All(name => !string.IsNullOrWhiteSpace(name)), "A mutation card had no name.");
        Require(cardNames.Distinct().Count() == 3, "Mutation cards were not three distinct choices.");

        if (mutationIndex == 0)
        {
            mutationUi._UnhandledInput(new InputEventAction { Action = "pause", Pressed = true });
            Require(mutationUi.IsConfirmingAbandon, "Exported mutation UI did not open abandon confirmation.");
            await WaitPhysicsFrames(12);
            mutationUi._UnhandledInput(new InputEventAction { Action = "pause", Pressed = true });
            Require(!mutationUi.IsConfirmingAbandon, "Exported mutation UI did not cancel abandon confirmation.");
            await WaitPhysicsFrames(12);
        }

        for (var index = 0; index < mutationIndex; index++)
        {
            mutationUi._UnhandledInput(new InputEventAction { Action = "move_right", Pressed = true });
            await WaitPhysicsFrames(12);
        }
        Require(mutationUi.FocusIndex == mutationIndex, "Keyboard navigation focused the wrong mutation card.");

        mutationUi._UnhandledInput(new InputEventAction { Action = "ui_accept", Pressed = true });
        var expectedMutation = mutationIndex switch
        {
            0 => MutationId.WhirlingBlade,
            1 => MutationId.Aftershock,
            2 => MutationId.Piercing,
            _ => MutationId.None,
        };
        Require(player.SelectedMutation == expectedMutation, "Confirm selected the wrong mutation.");
        await WaitFor(
            () => controller.CurrentPhase == RunPhase.MutationPractice,
            150,
            "Mutation selection did not resume gameplay after the arena transition.");

        var dummy = GetNode<TrainingDummy>("../TrainingDummy");
        dummy.ActivateForTest();
        dummy.AttackRange = 0.0f;
        var dummyHealth = GetNode<HealthComponent>("../TrainingDummy/Health");
        var healthBefore = dummyHealth.CurrentHealth;

        if (expectedMutation == MutationId.Aftershock)
        {
            player.RollSpeed = 0.0f;
            dummy.GlobalPosition = player.GlobalPosition + Vector3.Right;
            Require(player.BeginRollForDirection(Vector3.Right), "Aftershock roll could not begin.");
            await WaitPhysicsFrames(32);
            Require(player.AftershockTriggerCount == 1, "Aftershock did not trigger exactly once.");
            Require(
                Mathf.IsEqualApprox(dummyHealth.CurrentHealth, healthBefore - 14.0f),
                "Aftershock did not deal 0.7x base damage.");
            return;
        }

        dummy.GlobalPosition = player.GlobalPosition + Vector3.Right * 2.4f;
        Require(player.BeginAttackForDirection(Vector3.Right), "Mutation attack could not begin.");
        if (expectedMutation == MutationId.WhirlingBlade)
        {
            // Attack windows are animation-synced, so the sequence spans the
            // authored clip rather than a short fixed timer. The second pass
            // also swings its own arc, which does not retrace the primary
            // blade's path, so the target is re-anchored to the live Whirling
            // socket once that stage owns the damage window.
            var whirlingTipSocket =
                GetNode<BoneAttachment3D>("../Player/VisualRoot/WhirlingTipSocket");
            await WaitFor(
                () => player.State == PlayerController.PlayerState.AttackRecovery,
                60,
                "Whirling Blade did not reach recovery after its first pass.");
            Require(
                Mathf.IsEqualApprox(dummyHealth.CurrentHealth, healthBefore - 20.0f),
                "Whirling Blade's first pass did not deal exactly base damage.");

            await WaitFor(
                () => player.WhirlSecondPassCount == 1,
                60,
                "Whirling Blade did not fire its second pass.");
            dummy.GlobalPosition = whirlingTipSocket.GlobalPosition;
            await WaitPhysicsFrames(30);
            Require(
                Mathf.IsEqualApprox(dummyHealth.CurrentHealth, healthBefore - 32.0f),
                "Whirling Blade did not deal base plus 0.6x damage.");
        }
        else
        {
            await WaitFor(
                () => dummyHealth.CurrentHealth < healthBefore,
                60,
                "Piercing did not connect within its animation-synced damage window.");
            await WaitPhysicsFrames(20);
            Require(player.WhirlSecondPassCount == 0, "Piercing incorrectly fired a Whirling Blade pass.");
            Require(
                Mathf.IsEqualApprox(dummyHealth.CurrentHealth, healthBefore - 20.0f),
                "Piercing did not deal exactly base damage.");
        }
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

    private async Task WaitPhysicsFrames(int count)
    {
        for (var frame = 0; frame < count; frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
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
