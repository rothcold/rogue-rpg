using System;
using Godot;

namespace ShiftingArena.Cameras;

/// <summary>
/// Follows its target and layers in shake noise plus directional hit
/// impulses. Runs in <see cref="Node.ProcessModeEnum.Always"/> and decays
/// against an injectable monotonic clock (not frame delta) so impact
/// feedback keeps advancing while the gameplay tree is paused for hit-stop,
/// and so tests can drive it deterministically.
/// </summary>
public partial class CameraRig3D : Node3D
{
    [Export] public NodePath TargetPath { get; set; } = new("../Player");
    [Export] public float FollowSharpness { get; set; } = 12.0f;

    private Node3D _target = null!;
    private Vector3 _followPosition;
    private double _shakeDeadline;
    private float _shakeStrength;
    private double _impactDeadline;
    private float _impactStrength;
    private Vector3 _impactDirection;

    /// <summary>Unscaled monotonic time source. Swappable in tests.</summary>
    internal Func<double> MonotonicSecondsProvider { get; set; } = () => Time.GetTicksUsec() / 1_000_000.0;

    public override void _EnterTree()
    {
        ProcessMode = ProcessModeEnum.Always;
    }

    public override void _Ready()
    {
        _target = GetNode<Node3D>(TargetPath);
        _followPosition = _target.GlobalPosition;
        GlobalPosition = _followPosition;
    }

    public override void _Process(double delta)
    {
        var target = _target.GlobalPosition;
        var weight = 1.0f - Mathf.Exp(-FollowSharpness * (float)delta);
        _followPosition = _followPosition.Lerp(target, weight);

        var now = MonotonicSecondsProvider();
        var offset = Vector3.Zero;

        var shakeRemaining = (float)(_shakeDeadline - now);
        if (shakeRemaining > 0.0f)
        {
            var ticks = (float)now;
            var fade = Mathf.Clamp(shakeRemaining * 8.0f, 0.0f, 1.0f);
            offset += new Vector3(
                Mathf.Sin(ticks * 73.0f),
                0.0f,
                Mathf.Cos(ticks * 61.0f)) * (_shakeStrength * fade);
        }

        var impactRemaining = (float)(_impactDeadline - now);
        if (impactRemaining > 0.0f)
        {
            var fade = Mathf.Clamp(impactRemaining * 8.0f, 0.0f, 1.0f);
            offset += _impactDirection * (_impactStrength * fade);
        }

        GlobalPosition = _followPosition + offset;
    }

    public void RequestShake(float strength, float duration)
    {
        _shakeStrength = Mathf.Max(_shakeStrength, strength);
        _shakeDeadline = Math.Max(_shakeDeadline, MonotonicSecondsProvider() + duration);
    }

    /// <summary>
    /// A short directional kick (e.g. a confirmed hit) layered on top of any
    /// active noise shake. <paramref name="direction"/> should already be
    /// normalized; <see cref="Vector3.Zero"/> produces noise only.
    /// </summary>
    public void RequestImpact(Vector3 direction, float strength, float duration)
    {
        _impactDirection = direction;
        _impactStrength = Mathf.Max(_impactStrength, strength);
        _impactDeadline = Math.Max(_impactDeadline, MonotonicSecondsProvider() + duration);
    }
}
