using System;
using Godot;
using ShiftingArena.Actors.Player;
using ShiftingArena.Combat;
using ShiftingArena.Encounters;
using ShiftingArena.Enemies;
using ShiftingArena.Run;

namespace ShiftingArena.Tests.Integration;

public partial class T3ExportSmoke : Node
{
    public override async void _Ready()
    {
        if (!Array.Exists(OS.GetCmdlineUserArgs(), value => value == "--t3-combat-smoke"))
        {
            return;
        }

        ProcessMode = ProcessModeEnum.Always;
        try
        {
            var controller = GetNode<RunController>("../RunController");
            GetNode<EncounterController>("../EncounterController").ProcessMode = ProcessModeEnum.Disabled;
            var player = GetNode<PlayerController>("../Player");
            var dummy = GetNode<TrainingDummy>("../TrainingDummy");
            var dummyHealth = dummy.GetNode<HealthComponent>("Health");
            dummy.ActivateForTest();
            dummy.AttackRange = 0.0f;

            controller.RequestStart();
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);

            for (var attack = 0; attack < 3; attack++)
            {
                if (!player.BeginAttackForDirection(Vector3.Right))
                {
                    throw new InvalidOperationException($"Could not begin attack {attack + 1}.");
                }

                for (var frame = 0; frame < 55; frame++)
                {
                    await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                }
            }

            if (!dummyHealth.IsDead)
            {
                throw new InvalidOperationException("Training enemy survived three attacks.");
            }

            GD.Print("T3_COMBAT_PASS");
            GetTree().Paused = false;
            GetTree().Quit(0);
        }
        catch (Exception exception)
        {
            GetTree().Paused = false;
            GD.PushError($"T3_COMBAT_FAIL: {exception.Message}");
            GetTree().Quit(1);
        }
    }
}
