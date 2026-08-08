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

    private const float MinimumCapsuleLength = 0.02f;
    private const float MinimumCapsuleRadius = 0.02f;

    /// <summary>
    /// Per-query result cap. Matches the bounded synthetic 32-hurtbox
    /// fixture in the performance route, so worst-case query cost is
    /// measured rather than assumed.
    /// </summary>
    public const int MaximumQueryResults = 32;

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
    private CapsuleShape3D? _sweepCapsule;
    private PhysicsShapeQueryParameters3D? _sweepQuery;

    public bool IsActive { get; private set; }
    public int SuccessfulHitCount { get; private set; }

    /// <summary>
    /// Run-cumulative shape queries issued by <see cref="SweepSegment"/>.
    /// Never reset by activation, so a performance route can prove collision
    /// work actually happened instead of reporting an idle frame time.
    /// </summary>
    public int SweepQueryCount { get; private set; }

    /// <summary>Run-cumulative colliders returned by those queries.</summary>
    public int ReturnedColliderCount { get; private set; }

    /// <summary>Run-cumulative accepted hits across every activation.</summary>
    public int AcceptedHitCount { get; private set; }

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

    /// <summary>
    /// Arms the swept blade path. Unlike <see cref="Activate"/> and
    /// <see cref="ActivateBox"/>, monitoring stays off: every accepted hit
    /// comes from an explicit <see cref="SweepSegment"/> query, never from
    /// the broad-phase <c>AreaEntered</c> signal.
    /// </summary>
    public void ActivateSweep(DamageInfo damage)
    {
        _damage = damage;
        _hitTargets.Clear();
        SuccessfulHitCount = 0;
        IsActive = true;
        Monitoring = false;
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

        if (_hitTargets.Contains(hurtbox.GetInstanceId()))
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

        return TryAcceptHit(hurtbox);
    }

    /// <summary>
    /// Queries the physics space for the blade segment's motion between the
    /// previous and current physics sample, covering both endpoints'
    /// movement (base, blade midpoint, and tip) so no query represents only
    /// the tip's own path. Degenerate segments still query a minimum-length
    /// capsule so boundary contacts remain testable. Every accepted result
    /// passes through the same faction, invulnerability, validity, and
    /// per-activation deduplication rules as <see cref="TryHit"/>.
    /// </summary>
    public int SweepSegment(
        Vector3 previousBase,
        Vector3 previousTip,
        Vector3 currentBase,
        Vector3 currentTip,
        float radius)
    {
        if (!IsActive || !IsInsideTree())
        {
            return 0;
        }

        var spaceState = GetWorld3D().DirectSpaceState;
        var accepted = QueryCapsuleSegment(spaceState, previousBase, currentBase, radius);
        accepted += QueryCapsuleSegment(
            spaceState,
            Vector3Lerp(previousBase, previousTip, 0.5f),
            Vector3Lerp(currentBase, currentTip, 0.5f),
            radius);
        accepted += QueryCapsuleSegment(spaceState, previousTip, currentTip, radius);
        return accepted;
    }

    private int QueryCapsuleSegment(
        PhysicsDirectSpaceState3D spaceState,
        Vector3 pointA,
        Vector3 pointB,
        float radius)
    {
        _sweepCapsule ??= new CapsuleShape3D();
        _sweepQuery ??= new PhysicsShapeQueryParameters3D
        {
            Shape = _sweepCapsule,
            CollideWithAreas = true,
            CollideWithBodies = false,
        };

        _sweepCapsule.Radius = Mathf.Max(radius, MinimumCapsuleRadius);
        _sweepCapsule.Height = Mathf.Max(pointA.DistanceTo(pointB), MinimumCapsuleLength);
        _sweepQuery.CollisionMask = CollisionMask;
        _sweepQuery.Transform = CapsuleSegmentTransform(pointA, pointB);

        var accepted = 0;
        var results = spaceState.IntersectShape(_sweepQuery, MaximumQueryResults);
        SweepQueryCount++;
        ReturnedColliderCount += results.Count;
        foreach (var result in results)
        {
            if (result.TryGetValue("collider", out var colliderVariant) &&
                colliderVariant.AsGodotObject() is Hurtbox3D hurtbox &&
                TryAcceptHit(hurtbox))
            {
                accepted++;
            }
        }
        return accepted;
    }

    private bool TryAcceptHit(Hurtbox3D hurtbox)
    {
        if (!IsInstanceValid(hurtbox))
        {
            return false;
        }

        var targetId = hurtbox.GetInstanceId();
        if (_hitTargets.Contains(targetId))
        {
            return false;
        }

        _hitTargets.Add(targetId);
        if (!hurtbox.TryReceiveHit(_damage))
        {
            return false;
        }

        SuccessfulHitCount++;
        AcceptedHitCount++;
        EmitSignal(SignalName.HitConfirmed, _damage.Tag, hurtbox.GlobalPosition);
        return true;
    }

    private static Vector3 Vector3Lerp(Vector3 a, Vector3 b, float weight)
    {
        return a + ((b - a) * weight);
    }

    private static Transform3D CapsuleSegmentTransform(Vector3 pointA, Vector3 pointB)
    {
        var midpoint = (pointA + pointB) * 0.5f;
        var offset = pointB - pointA;
        if (offset.LengthSquared() <= 0.0000001f)
        {
            return new Transform3D(Basis.Identity, midpoint);
        }

        return new Transform3D(BasisAligningYAxis(offset.Normalized()), midpoint);
    }

    private static Basis BasisAligningYAxis(Vector3 direction)
    {
        var dot = Mathf.Clamp(Vector3.Up.Dot(direction), -1.0f, 1.0f);
        if (dot > 0.9999f)
        {
            return Basis.Identity;
        }
        if (dot < -0.9999f)
        {
            return Basis.Identity.Rotated(Vector3.Right, Mathf.Pi);
        }

        var axis = Vector3.Up.Cross(direction).Normalized();
        return Basis.Identity.Rotated(axis, Mathf.Acos(dot));
    }

    private void OnAreaEntered(Area3D area)
    {
        if (area is Hurtbox3D hurtbox)
        {
            TryHit(hurtbox);
        }
    }
}
