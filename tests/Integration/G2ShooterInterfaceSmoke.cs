using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using ShiftingArena.Enemies;
using ShiftingArena.Encounters;
using ShiftingArena.Presentation;
using ShiftingArena.Run;

namespace ShiftingArena.Tests.Integration;

public partial class G2ShooterInterfaceSmoke : Node
{
    private const float MaximumFootSlideMeters = 0.1f;
    private const float MaximumMuzzleOriginErrorMeters = 0.25f;

    public override async void _Ready()
    {
        if (!Array.Exists(OS.GetCmdlineUserArgs(), value => value == "--g2-interface-smoke"))
        {
            return;
        }

        ProcessMode = ProcessModeEnum.Always;
        try
        {
            var (footSlide, muzzleError) = await RunInterfaceRoute();
            GD.Print(
                $"G2_INTERFACE_PASS max_foot_slide_m={footSlide:0.###} " +
                $"max_muzzle_origin_error_m={muzzleError:0.###}");
            GetTree().Quit(0);
        }
        catch (Exception exception)
        {
            GetTree().Paused = false;
            GD.PushError($"G2_INTERFACE_FAIL: {exception.Message}");
            GetTree().Quit(1);
        }
    }

    private async Task<(float FootSlide, float MuzzleError)> RunInterfaceRoute()
    {
        var controller = GetNode<RunController>("../RunController");
        GetNode<EncounterController>("../EncounterController").ProcessMode =
            ProcessModeEnum.Disabled;
        controller.RequestStart();
        await WaitFor(() => controller.CurrentPhase == RunPhase.ActI, 10,
            "G2 interface smoke did not enter ACT I.");

        var shooter = GD.Load<PackedScene>("res://scenes/enemies/ShooterEnemy.tscn")
            .Instantiate<ShooterEnemy>();
        GetNode<Node3D>("../EnemyContainer").AddChild(shooter);
        shooter.GlobalPosition = new Vector3(4.0f, 0.75f, 0.0f);
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        shooter.SetPhysicsProcess(false);

        var animationTree =
            shooter.GetNode<ShooterAnimationTree>("VisualRoot/AnimationTree");
        Require(animationTree.ContractReady, "Shooter animation tree contract was not ready.");
        var skeleton =
            shooter.GetNode<Skeleton3D>("VisualRoot/G2Proxy/ShooterRig/Skeleton3D");
        var visualState = shooter.GetNode<VisualStateDriver>("VisualStateDriver");
        var socket = shooter.GetNode<BoneAttachment3D>("VisualRoot/WeaponTipSocket");

        var footBones = new[] { "FootFrontL", "FootFrontR", "FootRear" };
        var origins = new Dictionary<string, Vector3>();
        foreach (var footBone in footBones)
        {
            var index = skeleton.FindBone(footBone);
            Require(index >= 0, $"Shooter skeleton was missing test foot bone {footBone}.");
            origins[footBone] = skeleton.GetBoneGlobalPose(index).Origin;
        }

        visualState.SetState("move", true);
        var maximumFootSlide = 0.0f;
        for (var frame = 0; frame < 40; frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            foreach (var footBone in footBones)
            {
                var current = skeleton.GetBoneGlobalPose(skeleton.FindBone(footBone)).Origin;
                var delta = current - origins[footBone];
                delta.Y = 0.0f;
                maximumFootSlide = Mathf.Max(maximumFootSlide, delta.Length());
            }
        }
        Require(maximumFootSlide <= MaximumFootSlideMeters,
            $"Shooter move clip foot slide was {maximumFootSlide:0.###} m.");

        visualState.SetState("aim", false);
        var maximumMuzzleError = 0.0f;
        for (var frame = 0; frame < 20; frame++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            maximumMuzzleError = Mathf.Max(
                maximumMuzzleError,
                shooter.ResolveProjectileOriginForTest().DistanceTo(socket.GlobalPosition));
        }
        shooter.FireForTest();
        maximumMuzzleError = Mathf.Max(
            maximumMuzzleError,
            shooter.LastProjectileSpawnPositionForTest.DistanceTo(socket.GlobalPosition));
        Require(maximumMuzzleError <= MaximumMuzzleOriginErrorMeters,
            $"Shooter muzzle origin error was {maximumMuzzleError:0.###} m.");
        return (maximumFootSlide, maximumMuzzleError);
    }

    private async Task WaitFor(Func<bool> predicate, int deadlineFrames, string message)
    {
        for (var frame = 0; frame < deadlineFrames; frame++)
        {
            if (predicate())
            {
                return;
            }
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }
        Require(predicate(), message);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}
