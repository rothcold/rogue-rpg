using System;
using System.Collections.Generic;
using Godot;

namespace ShiftingArena.Presentation;

/// <summary>
/// Keeps gameplay controllers authoritative while translating their state into
/// optional model animation parameters. The graybox scenes can use the same
/// contract before an AnimationTree is attached.
/// </summary>
public partial class VisualStateDriver : Node
{
    private static readonly StringName DefaultStateRequestParameter =
        new("parameters/base_state/transition_request");
    private static readonly StringName DefaultMoveSpeedParameter =
        new("parameters/move_speed/scale");
    private static readonly StringName DefaultMoveBlendParameter =
        new("parameters/move/blend_position");
    private static readonly StringName DefaultOneShotRequestParameter =
        new("parameters/one_shot/request");
    private static readonly StringName DefaultOneShotStateParameter =
        new("parameters/one_shot_state/transition_request");
    private static readonly StringName DefaultHitReactionRequestParameter =
        new("parameters/hit_reaction/request");
    private static readonly StringName DefaultHitFlashParameter =
        new("hit_flash");

    [Export] public NodePath VisualRootPath { get; set; } = new("../VisualRoot");
    [Export] public NodePath AnimationTreePath { get; set; } = new("../VisualRoot/AnimationTree");
    [Export] public StringName StateRequestParameter { get; set; } = DefaultStateRequestParameter;
    [Export] public StringName MoveSpeedParameter { get; set; } = DefaultMoveSpeedParameter;
    [Export] public StringName MoveBlendParameter { get; set; } = DefaultMoveBlendParameter;
    [Export] public StringName OneShotRequestParameter { get; set; } = DefaultOneShotRequestParameter;
    [Export] public StringName OneShotStateParameter { get; set; } = DefaultOneShotStateParameter;
    [Export] public StringName HitReactionRequestParameter { get; set; } =
        DefaultHitReactionRequestParameter;
    [Export] public StringName HitFlashShaderParameter { get; set; } = DefaultHitFlashParameter;
    [Export(PropertyHint.Range, "0.02,0.5,0.01")]
    public float HitFlashSeconds { get; set; } = 0.12f;
    [Export] public bool ForceSilhouetteMaterial { get; set; }

    public string CurrentClip { get; private set; } = string.Empty;
    public bool CurrentClipLoops { get; private set; }
    public string LastOneShotClip { get; private set; } = string.Empty;
    public int OneShotCount { get; private set; }
    public int HitReactionCount { get; private set; }
    public float NormalizedMoveSpeed { get; private set; }
    public Vector2 MoveBlend { get; private set; }
    public float HitFlashStrength { get; private set; }

    private Node3D? _visualRoot;
    private AnimationTree? _animationTree;
    private Tween? _hitFlashTween;
    private StandardMaterial3D? _silhouetteMaterial;
    private readonly HashSet<StringName> _animationProperties = [];

    public override void _Ready()
    {
        _visualRoot = GetNodeOrNull<Node3D>(VisualRootPath);
        _animationTree = GetNodeOrNull<AnimationTree>(AnimationTreePath);
        if (ForceSilhouetteMaterial && _visualRoot is not null)
        {
            _silhouetteMaterial = CreateSilhouetteMaterial();
            ApplySilhouetteMaterial(_visualRoot, _silhouetteMaterial);
        }
        CacheAnimationProperties();
    }

    public override void _ExitTree()
    {
        _hitFlashTween?.Kill();
        _hitFlashTween = null;

        if (_visualRoot is not null && _silhouetteMaterial is not null)
        {
            ClearSilhouetteMaterial(_visualRoot, _silhouetteMaterial);
        }

        _silhouetteMaterial?.Dispose();
        _silhouetteMaterial = null;
        _animationProperties.Clear();
        _animationTree = null;
        _visualRoot = null;
    }

    public void SetState(string clipName, bool loop)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(clipName);
        if (CurrentClip == clipName && CurrentClipLoops == loop)
        {
            return;
        }

        CurrentClip = clipName;
        CurrentClipLoops = loop;
        TrySetAnimationParameter(StateRequestParameter, clipName);
        if (clipName == "hurt")
        {
            PlayHitReactionFlash();
        }
    }

    public void SetMoveSpeed(float normalizedSpeed)
    {
        NormalizedMoveSpeed = Mathf.Clamp(normalizedSpeed, 0.0f, 1.0f);
        TrySetAnimationParameter(MoveSpeedParameter, NormalizedMoveSpeed);
    }

    public void SetMoveBlend(Vector2 relativeDirection)
    {
        MoveBlend = relativeDirection.LimitLength(1.0f);
        TrySetAnimationParameter(MoveBlendParameter, MoveBlend);
    }

    public void SetDirectionalMovement(
        Vector3 worldMoveDirection,
        Vector3 worldFacingDirection,
        float normalizedSpeed)
    {
        SetMoveSpeed(normalizedSpeed);
        SetMoveBlend(CalculateDirectionalBlend(worldMoveDirection, worldFacingDirection));
    }

    public void PlayOneShot(string clipName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(clipName);
        LastOneShotClip = clipName;
        OneShotCount++;
        TrySetAnimationParameter(OneShotStateParameter, clipName);
        TrySetAnimationParameter(OneShotRequestParameter, 1);
    }

    public void PlayHitReactionFlash()
    {
        if (!IsInsideTree())
        {
            SetHitFlashStrength(1.0f);
            return;
        }

        _hitFlashTween?.Kill();
        SetHitFlashStrength(1.0f);
        _hitFlashTween = CreateTween();
        _hitFlashTween.TweenMethod(
            Callable.From<float>(SetHitFlashStrength),
            1.0f,
            0.0f,
            HitFlashSeconds);
    }

    public void PlayHitReaction()
    {
        HitReactionCount++;
        PlayHitReactionFlash();
        TrySetAnimationParameter(HitReactionRequestParameter, 1);
    }

    internal static Vector2 CalculateDirectionalBlend(
        Vector3 worldMoveDirection,
        Vector3 worldFacingDirection)
    {
        var move = FlattenAndNormalize(worldMoveDirection);
        var forward = FlattenAndNormalize(worldFacingDirection);
        if (move == Vector3.Zero || forward == Vector3.Zero)
        {
            return Vector2.Zero;
        }

        var right = forward.Cross(Vector3.Up).Normalized();
        return new Vector2(move.Dot(right), move.Dot(forward)).LimitLength(1.0f);
    }

    private static Vector3 FlattenAndNormalize(Vector3 value)
    {
        value.Y = 0.0f;
        return value.LengthSquared() > 0.0001f ? value.Normalized() : Vector3.Zero;
    }

    private void SetHitFlashStrength(float value)
    {
        HitFlashStrength = Mathf.Clamp(value, 0.0f, 1.0f);
        var visualRoot = _visualRoot;
        if (visualRoot is null || string.IsNullOrEmpty(HitFlashShaderParameter.ToString()))
        {
            return;
        }

        ApplyHitFlashRecursive(visualRoot, HitFlashStrength);
    }

    private void ApplyHitFlashRecursive(Node node, float value)
    {
        if (node is GeometryInstance3D geometry)
        {
            geometry.SetInstanceShaderParameter(HitFlashShaderParameter, value);
        }

        foreach (var child in node.GetChildren())
        {
            ApplyHitFlashRecursive(child, value);
        }
    }

    private static StandardMaterial3D CreateSilhouetteMaterial()
    {
        return new StandardMaterial3D
        {
            AlbedoColor = Colors.Black,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Roughness = 1.0f,
            ResourceLocalToScene = true,
        };
    }

    private static void ApplySilhouetteMaterial(Node node, Material material)
    {
        if (node is GeometryInstance3D geometry)
        {
            geometry.MaterialOverride = material;
        }

        foreach (var child in node.GetChildren())
        {
            ApplySilhouetteMaterial(child, material);
        }
    }

    private static void ClearSilhouetteMaterial(Node node, Material material)
    {
        if (node is GeometryInstance3D geometry &&
            geometry.MaterialOverride == material)
        {
            geometry.MaterialOverride = null;
        }

        foreach (var child in node.GetChildren())
        {
            ClearSilhouetteMaterial(child, material);
        }
    }

    private void TrySetAnimationParameter(StringName parameter, Variant value)
    {
        var animationTree = _animationTree;
        if (animationTree is null || string.IsNullOrEmpty(parameter.ToString()) ||
            !_animationProperties.Contains(parameter))
        {
            return;
        }

        animationTree.Set(parameter, value);
    }

    private void CacheAnimationProperties()
    {
        _animationProperties.Clear();
        if (_animationTree is null)
        {
            return;
        }

        foreach (var property in _animationTree.GetPropertyList())
        {
            if (property.TryGetValue("name", out var name) &&
                !string.IsNullOrEmpty(name.AsString()))
            {
                _animationProperties.Add(name.AsStringName());
            }
        }
    }
}
