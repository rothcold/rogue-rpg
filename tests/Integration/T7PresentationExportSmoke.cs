using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using ShiftingArena.Actors.Player;
using ShiftingArena.Combat;
using ShiftingArena.Encounters;
using ShiftingArena.Enemies;
using ShiftingArena.Presentation;
using ShiftingArena.Run;
using ShiftingArena.Ui;

namespace ShiftingArena.Tests.Integration;

public partial class T7PresentationExportSmoke : Node
{
    public override async void _Ready()
    {
        if (!Array.Exists(OS.GetCmdlineUserArgs(), value => value == "--t7-presentation-smoke"))
        {
            return;
        }

        ProcessMode = ProcessModeEnum.Always;
        try
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            await RunPresentationSmoke();
            GD.Print("T7_PRESENTATION_PASS");
            GetTree().Quit(0);
        }
        catch (Exception exception)
        {
            GetTree().Paused = false;
            GD.PushError($"T7_PRESENTATION_FAIL: {exception.Message}");
            GetTree().Quit(1);
        }
    }

    private async Task RunPresentationSmoke()
    {
        var controller = GetNode<RunController>("../RunController");
        var presentation = GetNode<PresentationDirector>("../PresentationDirector");
        var encounter = GetNode<EncounterController>("../EncounterController");
        var player = GetNode<PlayerController>("../Player");
        var enemies = GetNode<Node3D>("../EnemyContainer");
        encounter.ProcessMode = ProcessModeEnum.Disabled;
        GetNode<Hurtbox3D>("../Player/Hurtbox").IsInvulnerable = true;

        Require(!GetNode<Control>("../HUD/DebugPanel").Visible, "Debug panel was visible in the exported build.");
        Require(GetNode<Control>("../HUD/ContextHUD").Visible, "Context HUD was hidden in the exported build.");
        Require(GetNode<Node3D>("../ArenaBoundary").GetChildCount() == 4, "Arena boundary was incomplete.");
        Require(GetNode<OmniLight3D>("../SafePad/SafePadLight").LightEnergy > 0.0f, "Safe pad was not illuminated.");

        controller.RequestStart();
        await WaitFor(() => controller.CurrentPhase == RunPhase.ActI, 10, "Presentation smoke did not enter ACT I.");

        Require(player.BeginAttackForDirection(Vector3.Right), "Base slash could not begin.");
        await WaitFor(() => GetNode<Node3D>("../Player/AttackVisual").Visible, 20, "Base slash had no visual.");
        Require(GetNode<Node3D>("../Player/AttackVisual/Slash").Visible, "Base slash used the wrong visual language.");
        await WaitFor(() => player.State == PlayerController.PlayerState.Move, 90, "Base slash did not recover.");

        player.SetMutation(MutationId.Piercing);
        Require(player.BeginAttackForDirection(Vector3.Right), "Piercing attack could not begin.");
        await WaitFor(() => GetNode<Node3D>("../Player/AttackVisual").Visible, 20, "Piercing had no visual.");
        Require(GetNode<Node3D>("../Player/AttackVisual/Pierce").Visible, "Piercing did not use its narrow cyan visual.");
        await WaitFor(() => player.State == PlayerController.PlayerState.Move, 90, "Piercing did not recover.");

        player.SetMutation(MutationId.Aftershock);
        player.RollSpeed = 0.0f;
        Require(player.BeginRollForDirection(Vector3.Right), "Aftershock roll could not begin.");
        await WaitFor(() => player.AftershockTriggerCount == 1, 40, "Aftershock did not trigger.");
        Require(GetNode<Node3D>("../Player/AttackVisual/Aftershock").Visible, "Aftershock had no landing-area visual.");

        controller.RequestActCleared();
        await WaitFor(() => controller.CurrentPhase == RunPhase.Mutation1, 10, "Presentation smoke did not reach mutation UI.");
        GetNode<MutationSelectUI>("../HUD/MutationOverlay").ConfirmSelection(0);
        await WaitFor(() => presentation.BossPaletteActive, 10, "Arena shift did not activate its palette.");
        Require(GetNode<MeshInstance3D>("../BossFloorGlow").Visible, "Boss floor glow remained hidden.");
        Require(GetNode<Control>("../HUD/TransitionOverlay").Visible, "Arena shift banner remained hidden.");
        Require(presentation.LastCue == "arena_shift", "Arena shift did not play its dedicated audio cue.");
        await WaitFor(
            () => controller.CurrentPhase == RunPhase.MutationPractice,
            150,
            "Arena shift did not resume mutation practice.");

        var chaser = GD.Load<PackedScene>("res://scenes/enemies/ChaserEnemy.tscn").Instantiate<ChaserEnemy>();
        chaser.TeachingSweep = true;
        enemies.AddChild(chaser);
        chaser.GlobalPosition = player.GlobalPosition + (Vector3.Right * 2.4f);
        await WaitFor(() => chaser.GetNode<MeshInstance3D>("Telegraph").Visible, 20, "Teaching sweep had no range telegraph.");
        chaser.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        var shooter = GD.Load<PackedScene>("res://scenes/enemies/ShooterEnemy.tscn").Instantiate<ShooterEnemy>();
        enemies.AddChild(shooter);
        shooter.GlobalPosition = player.GlobalPosition + (Vector3.Right * 5.0f);
        await WaitFor(() => shooter.GetNode<MeshInstance3D>("AimLine").Visible, 50, "Shooter had no aim-line telegraph.");
        shooter.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

        controller.RequestPracticeCleared();
        await WaitFor(() => controller.CurrentPhase == RunPhase.MiniBoss, 10, "Presentation smoke did not enter MiniBoss.");
        var boss = GD.Load<PackedScene>("res://scenes/enemies/MiniBoss.tscn").Instantiate<MiniBoss>();
        enemies.AddChild(boss);
        boss.GlobalPosition = player.GlobalPosition + (Vector3.Right * 1.8f);
        await WaitFor(() => boss.GetNode<MeshInstance3D>("MeleeTelegraph").Visible, 20, "Boss melee had no range telegraph.");
        await WaitFor(() => presentation.BossHudVisible, 10, "Boss health HUD remained hidden.");
        await WaitFor(
            () => boss.GetNode<MeshInstance3D>("RangedTelegraph").Visible,
            120,
            "Boss ranged attack had no distinct telegraph.");
        Require(boss.GetNode<MeshInstance3D>("AimLine").Visible, "Boss ranged telegraph had no aim line.");

        var projectile = new EnemyProjectile();
        projectile.AddChild(new CollisionShape3D { Shape = new SphereShape3D { Radius = 0.2f } });
        enemies.AddChild(projectile);
        projectile.Initialize(Vector3.Right, 0.0f, 1.0f);
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        Require(projectile.GetNodeOrNull<MeshInstance3D>("ProjectileVisual") is not null,
            "Enemy projectile had no visible mesh.");
        Require(projectile.GetNodeOrNull<OmniLight3D>("ProjectileGlow") is not null,
            "Enemy projectile had no glow.");
        Require(presentation.CueCount >= 8, "Presentation smoke did not exercise the expected audio language.");
        Require(
            GetNode<Label>("../HUD/RunHUD/Objective").Text.Contains("READ", StringComparison.Ordinal),
            "Boss objective did not communicate the next action.");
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
