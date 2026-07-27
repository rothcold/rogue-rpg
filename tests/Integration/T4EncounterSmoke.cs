using System;
using System.Linq;
using Godot;
using ShiftingArena.Combat;
using ShiftingArena.Encounters;
using ShiftingArena.Enemies;
using ShiftingArena.Run;

namespace ShiftingArena.Tests.Integration;

public partial class T4EncounterSmoke : Node
{
    public override async void _Ready()
    {
        if (!Array.Exists(OS.GetCmdlineUserArgs(), value => value == "--t4-encounter-smoke"))
        {
            return;
        }

        ProcessMode = ProcessModeEnum.Always;
        try
        {
            var controller = GetNode<RunController>("../RunController");
            var encounter = GetNode<EncounterController>("../EncounterController");
            var enemies = GetNode<Node3D>("../EnemyContainer");
            GetNode<Hurtbox3D>("../Player/Hurtbox").IsInvulnerable = true;

            controller.RequestStart();
            await WaitPhysicsFrames(34);
            KillAll(enemies);
            await WaitPhysicsFrames(54);
            if (encounter.LivingEnemyCount != 2)
            {
                throw new InvalidOperationException("ACT I second wave did not contain two enemies.");
            }

            KillAll(enemies);
            await WaitPhysicsFrames(5);
            if (controller.CurrentPhase != RunPhase.Mutation1)
            {
                throw new InvalidOperationException("ACT I did not reach mutation selection.");
            }

            controller.RequestMutationSelected();
            await WaitPhysicsFrames(2);
            controller.RequestTransitionCompleted();
            await WaitPhysicsFrames(36);
            if (encounter.LivingEnemyCount != 2)
            {
                throw new InvalidOperationException("Mutation practice did not contain two enemies.");
            }

            KillAll(enemies);
            await WaitPhysicsFrames(5);
            if (controller.CurrentPhase != RunPhase.MiniBoss)
            {
                throw new InvalidOperationException("Practice wave did not advance to MiniBoss.");
            }

            GD.Print("T4_ENCOUNTER_PASS");
            GetTree().Quit(0);
        }
        catch (Exception exception)
        {
            GetTree().Paused = false;
            GD.PushError($"T4_ENCOUNTER_FAIL: {exception.Message}");
            GetTree().Quit(1);
        }
    }

    private async System.Threading.Tasks.Task WaitPhysicsFrames(int count)
    {
        for (var frame = 0; frame < count; frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }
    }

    private static void KillAll(Node3D container)
    {
        foreach (var enemy in container.GetChildren().OfType<EnemyBase>().ToArray())
        {
            enemy.Health.ApplyDamage(999.0f);
        }
    }
}
