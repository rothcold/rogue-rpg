using System.Collections.Generic;
using Godot;

namespace ShiftingArena.Combat;

public partial class Hitbox3D : Area3D
{
    [Signal]
    public delegate void HitConfirmedEventHandler(string tag, Vector3 position);

    private enum HitShape
    {
        Sector,
        Box,
    }

    private readonly HashSet<ulong> _hitTargets = new();
    private DamageInfo _damage;
    private Vector3 _origin;
    private Vector3 _forward = Vector3.Forward;
    private Vector3 _right = Vector3.Right;
    private float _range = float.PositiveInfinity;
    private float _minimumDot = -1.0f;
    private float _boxLength;
    private float _boxHalfWidth;
    private HitShape _shape = HitShape.Sector;

    public bool IsActive { get; private set; }
    public int SuccessfulHitCount { get; private set; }

    public override void _Ready()
    {
        Monitoring = false;
        AreaEntered += OnAreaEntered;
    }

    public void Activate(
        DamageInfo damage,
        Vector3 origin,
        Vector3 forward,
        float range = float.PositiveInfinity,
        float halfAngleDegrees = 180.0f)
    {
        _damage = damage;
        _origin = origin;
        _forward = forward.Normalized();
        _range = range;
        _minimumDot = Mathf.Cos(Mathf.DegToRad(halfAngleDegrees));
        _shape = HitShape.Sector;
        _hitTargets.Clear();
        SuccessfulHitCount = 0;
        IsActive = true;
        Monitoring = true;
    }

    public void ActivateBox(
        DamageInfo damage,
        Vector3 origin,
        Vector3 forward,
        float length,
        float width)
    {
        _damage = damage;
        _origin = origin;
        _forward = forward.Normalized();
        _right = _forward.Cross(Vector3.Up).Normalized();
        _boxLength = length;
        _boxHalfWidth = width * 0.5f;
        _shape = HitShape.Box;
        _hitTargets.Clear();
        SuccessfulHitCount = 0;
        IsActive = true;
        Monitoring = true;
    }

    public void Deactivate()
    {
        IsActive = false;
        Monitoring = false;
    }

    public bool TryHit(Hurtbox3D hurtbox)
    {
        if (!IsActive || !IsInstanceValid(hurtbox))
        {
            return false;
        }

        var targetId = hurtbox.GetInstanceId();
        if (_hitTargets.Contains(targetId))
        {
            return false;
        }

        var offset = hurtbox.GlobalPosition - _origin;
        var planarOffset = new Vector3(offset.X, 0.0f, offset.Z);

        if (_shape == HitShape.Box)
        {
            var forwardDistance = planarOffset.Dot(_forward);
            var lateralDistance = planarOffset.Dot(_right);
            if (forwardDistance < 0.0f || forwardDistance > _boxLength ||
                Mathf.Abs(lateralDistance) > _boxHalfWidth)
            {
                return false;
            }
        }
        else
        {
            if (planarOffset.Length() > _range)
            {
                return false;
            }

            if (planarOffset.LengthSquared() > 0.0001f &&
                _forward.Dot(planarOffset.Normalized()) < _minimumDot)
            {
                return false;
            }
        }

        _hitTargets.Add(targetId);
        if (!hurtbox.TryReceiveHit(_damage))
        {
            return false;
        }

        SuccessfulHitCount++;
        EmitSignal(SignalName.HitConfirmed, _damage.Tag, hurtbox.GlobalPosition);
        return true;
    }

    private void OnAreaEntered(Area3D area)
    {
        if (area is Hurtbox3D hurtbox)
        {
            TryHit(hurtbox);
        }
    }
}
