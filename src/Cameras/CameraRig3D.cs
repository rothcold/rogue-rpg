using Godot;

namespace ShiftingArena.Cameras;

public partial class CameraRig3D : Node3D
{
    [Export] public NodePath TargetPath { get; set; } = new("../Player");
    [Export] public float FollowSharpness { get; set; } = 12.0f;

    private Node3D _target = null!;
    private Vector3 _followPosition;
    private float _shakeRemaining;
    private float _shakeStrength;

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

        var offset = Vector3.Zero;
        if (_shakeRemaining > 0.0f)
        {
            _shakeRemaining -= (float)delta;
            var ticks = Time.GetTicksMsec() * 0.001f;
            var fade = Mathf.Clamp(_shakeRemaining * 8.0f, 0.0f, 1.0f);
            offset = new Vector3(
                Mathf.Sin(ticks * 73.0f),
                0.0f,
                Mathf.Cos(ticks * 61.0f)) * (_shakeStrength * fade);
        }

        GlobalPosition = _followPosition + offset;
    }

    public void RequestShake(float strength, float duration)
    {
        _shakeStrength = Mathf.Max(_shakeStrength, strength);
        _shakeRemaining = Mathf.Max(_shakeRemaining, duration);
    }
}
