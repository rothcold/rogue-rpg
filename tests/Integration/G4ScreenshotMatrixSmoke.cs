using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using ShiftingArena.Actors.Player;
using ShiftingArena.Combat;

namespace ShiftingArena.Tests.Integration;

/// <summary>
/// Captures the Tier 1 and Tier 2 G4 pose matrix in the real arena, using the
/// shipping orthographic camera, renderer, lighting, import scale, and model
/// wrappers. Grayscale is derived from the full-color frame; silhouette gets a
/// second render with a flat-black material override.
/// </summary>
public partial class G4ScreenshotMatrixSmoke : Node
{
    private readonly record struct PoseSpec(
        string Name,
        string Clip,
        float NormalizedTime,
        MutationId Mutation = MutationId.None);

    private static readonly float[] Tier1Angles =
        [0.0f, 45.0f, 90.0f, 135.0f, 180.0f, 225.0f, 270.0f, 315.0f];
    private static readonly float[] Tier2Angles = [0.0f, 90.0f, 180.0f];

    private static readonly PoseSpec[] PlayerTier1 =
    [
        new("idle", "idle", 0.45f),
        new("move", "move_fwd", 0.50f),
        new("attack_windup", "attack", 0.23f),
    ];

    private static readonly PoseSpec[] PlayerTier2 =
    [
        new("attack_active", "attack", 0.50f),
        new("hurt", "hurt", 0.52f),
        new("death", "death", 0.86f),
        new("roll", "roll", 0.55f),
        new("mutation_whirling", "whirl_second_hit", 0.50f, MutationId.WhirlingBlade),
        new("mutation_aftershock", "aftershock_burst", 0.42f, MutationId.Aftershock),
        new("mutation_piercing", "attack_piercing", 0.50f, MutationId.Piercing),
    ];

    private static readonly PoseSpec[] ChaserTier1 =
    [
        new("idle", "idle", 0.45f),
        new("move", "move", 0.50f),
        new("attack_windup", "windup", 0.72f),
    ];

    private static readonly PoseSpec[] ChaserTier2 =
    [
        new("attack_active", "attack", 0.50f),
        new("hurt", "hurt", 0.52f),
        new("death", "death", 0.86f),
    ];

    private static readonly PoseSpec[] ShooterTier1 =
    [
        new("idle", "idle", 0.45f),
        new("move", "move", 0.50f),
        new("attack_windup", "aim", 0.72f),
    ];

    private static readonly PoseSpec[] ShooterTier2 =
    [
        new("attack_active", "fire", 0.50f),
        new("hurt", "hurt", 0.52f),
        new("death", "death", 0.86f),
    ];

    private static readonly PoseSpec[] BossTier1 =
    [
        new("idle", "idle", 0.45f),
        new("move", "move", 0.50f),
        new("attack_windup", "melee_windup", 0.72f),
    ];

    private static readonly PoseSpec[] BossTier2 =
    [
        new("attack_active", "melee_attack", 0.50f),
        new("hurt", "hurt", 0.52f),
        new("death", "death", 0.86f),
        new("ranged_windup", "ranged_windup", 0.72f),
        new("ranged_active", "ranged_fire", 0.50f),
    ];

    private string _outputDirectory = string.Empty;
    private StandardMaterial3D? _silhouetteMaterial;
    private int _captureCount;

    public override async void _Ready()
    {
        if (!Array.Exists(
                OS.GetCmdlineUserArgs(),
                value => value == "--g4-screenshot-matrix"))
        {
            return;
        }

        ProcessMode = ProcessModeEnum.Always;
        try
        {
            _outputDirectory = ProjectSettings.GlobalizePath(
                "user://g4-screenshot-matrix");
            var directoryError = DirAccess.MakeDirRecursiveAbsolute(_outputDirectory);
            Require(directoryError == Error.Ok,
                $"Could not create G4 screenshot directory: {directoryError}.");

            _silhouetteMaterial = new StandardMaterial3D
            {
                AlbedoColor = Colors.Black,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Roughness = 1.0f,
            };

            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            PrepareArena();

            var main = GetParent<Node3D>();
            var player = main.GetNode<PlayerController>("Player");
            await CaptureRole(
                "player",
                player,
                player.GetNode<Node3D>("VisualRoot"),
                PlayerTier1,
                PlayerTier2,
                player);
            player.Visible = false;

            await CaptureEnemyRole(
                "chaser",
                "res://scenes/enemies/ChaserEnemy.tscn",
                ChaserTier1,
                ChaserTier2);
            await CaptureEnemyRole(
                "shooter",
                "res://scenes/enemies/ShooterEnemy.tscn",
                ShooterTier1,
                ShooterTier2);
            await CaptureEnemyRole(
                "boss",
                "res://scenes/enemies/MiniBoss.tscn",
                BossTier1,
                BossTier2);

            Require(_captureCount == 450,
                $"G4 screenshot matrix was incomplete ({_captureCount}/450 files).");
            GD.Print(
                $"G4_SCREENSHOT_MATRIX_PASS files={_captureCount} " +
                $"tier1_files=288 tier2_files=162 resolution=" +
                $"{(int)GetViewport().GetVisibleRect().Size.X}x" +
                $"{(int)GetViewport().GetVisibleRect().Size.Y} " +
                $"screenshot_dir={_outputDirectory}");
            GetTree().Quit(0);
        }
        catch (Exception exception)
        {
            GD.PushError($"G4_SCREENSHOT_MATRIX_FAIL: {exception.Message}");
            GetTree().Quit(1);
        }
    }

    public override void _ExitTree()
    {
        _silhouetteMaterial?.Dispose();
        _silhouetteMaterial = null;
    }

    private void PrepareArena()
    {
        var main = GetParent<Node3D>();
        main.GetNode<CanvasLayer>("HUD").Visible = false;
        main.GetNode<Node>("RunController").ProcessMode = ProcessModeEnum.Disabled;
        main.GetNode<Node>("EncounterController").ProcessMode = ProcessModeEnum.Disabled;
        main.GetNode<Node3D>("TrainingDummy").Visible = false;
        main.GetNode<Node3D>("BossFloorGlow").Visible = false;

        var player = main.GetNode<PlayerController>("Player");
        player.ProcessMode = ProcessModeEnum.Disabled;
        player.Position = new Vector3(0.0f, 0.8f, 0.0f);
        player.Visible = true;
    }

    private async Task CaptureEnemyRole(
        string role,
        string scenePath,
        IReadOnlyList<PoseSpec> tier1,
        IReadOnlyList<PoseSpec> tier2)
    {
        var main = GetParent<Node3D>();
        var enemy = GD.Load<PackedScene>(scenePath).Instantiate<Node3D>();
        main.GetNode<Node3D>("EnemyContainer").AddChild(enemy);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        enemy.ProcessMode = ProcessModeEnum.Disabled;
        enemy.Position = new Vector3(0.0f, 0.8f, 0.0f);
        var visualRoot = enemy.GetNode<Node3D>("VisualRoot");
        await CaptureRole(role, enemy, visualRoot, tier1, tier2);
        enemy.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task CaptureRole(
        string role,
        Node3D subject,
        Node3D visualRoot,
        IReadOnlyList<PoseSpec> tier1,
        IReadOnlyList<PoseSpec> tier2,
        PlayerController? player = null)
    {
        subject.Visible = true;
        var tree = visualRoot.GetNodeOrNull<AnimationTree>("AnimationTree");
        if (tree is not null)
        {
            tree.Active = false;
        }
        var animationPlayer = FindAnimationPlayer(visualRoot)
            ?? throw new InvalidOperationException(
                $"{role} had no imported AnimationPlayer.");

        await CaptureTier(
            "tier1",
            role,
            visualRoot,
            animationPlayer,
            tier1,
            Tier1Angles,
            player);
        await CaptureTier(
            "tier2",
            role,
            visualRoot,
            animationPlayer,
            tier2,
            Tier2Angles,
            player);
    }

    private async Task CaptureTier(
        string tier,
        string role,
        Node3D visualRoot,
        AnimationPlayer animationPlayer,
        IReadOnlyList<PoseSpec> poses,
        IReadOnlyList<float> angles,
        PlayerController? player)
    {
        foreach (var pose in poses)
        {
            if (player is not null)
            {
                player.SetMutation(pose.Mutation);
            }
            Require(animationPlayer.HasAnimation(pose.Clip),
                $"{role} screenshot pose was missing clip {pose.Clip}.");
            var animation = animationPlayer.GetAnimation(pose.Clip);
            animationPlayer.Play(pose.Clip);
            animationPlayer.Seek(animation.Length * pose.NormalizedTime, true);
            animationPlayer.Pause();
            foreach (var angle in angles)
            {
                visualRoot.Rotation = new Vector3(
                    visualRoot.Rotation.X,
                    Mathf.DegToRad(angle),
                    visualRoot.Rotation.Z);
                await CapturePose(tier, role, pose.Name, angle, visualRoot);
            }
        }
    }

    private async Task CapturePose(
        string tier,
        string role,
        string pose,
        float angle,
        Node3D visualRoot)
    {
        var directory = System.IO.Path.Combine(_outputDirectory, tier, role, pose);
        var directoryError = DirAccess.MakeDirRecursiveAbsolute(directory);
        Require(directoryError == Error.Ok,
            $"Could not create pose directory {directory}: {directoryError}.");

        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        var angleStem = $"deg{(int)angle:000}";
        var color = GetViewport().GetTexture().GetImage();
        Save(color, System.IO.Path.Combine(directory, $"{angleStem}-color.png"));

        var grayscale = Image.CreateFromData(
            color.GetWidth(),
            color.GetHeight(),
            false,
            color.GetFormat(),
            color.GetData());
        grayscale.Convert(Image.Format.L8);
        Save(grayscale, System.IO.Path.Combine(directory, $"{angleStem}-grayscale.png"));

        var savedOverrides = SetSilhouetteOverride(visualRoot);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        var silhouette = GetViewport().GetTexture().GetImage();
        Save(
            silhouette,
            System.IO.Path.Combine(directory, $"{angleStem}-silhouette.png"));
        RestoreMaterialOverrides(savedOverrides);
    }

    private Dictionary<GeometryInstance3D, Material?> SetSilhouetteOverride(Node root)
    {
        var saved = new Dictionary<GeometryInstance3D, Material?>();
        foreach (var geometry in DescendantsOfType<GeometryInstance3D>(root))
        {
            saved.Add(geometry, geometry.MaterialOverride);
            geometry.MaterialOverride = _silhouetteMaterial;
        }
        return saved;
    }

    private static void RestoreMaterialOverrides(
        IReadOnlyDictionary<GeometryInstance3D, Material?> saved)
    {
        foreach (var (geometry, material) in saved)
        {
            geometry.MaterialOverride = material;
        }
    }

    private void Save(Image image, string absolutePath)
    {
        var error = image.SavePng(absolutePath);
        Require(error == Error.Ok, $"Could not save screenshot {absolutePath}: {error}.");
        _captureCount++;
    }

    private static AnimationPlayer? FindAnimationPlayer(Node node)
    {
        if (node is AnimationPlayer animationPlayer)
        {
            return animationPlayer;
        }
        foreach (var child in node.GetChildren())
        {
            var found = FindAnimationPlayer(child);
            if (found is not null)
            {
                return found;
            }
        }
        return null;
    }

    private static IEnumerable<T> DescendantsOfType<T>(Node node) where T : Node
    {
        foreach (var child in node.GetChildren())
        {
            if (child is T typed)
            {
                yield return typed;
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
