using System.Collections.Generic;
using Godot;
using ShiftingArena.Combat;

namespace ShiftingArena.Enemies;

public partial class MiniBoss : EnemyBase
{
    private enum State
    {
        Chase,
        MeleeWindup,
        MeleeActive,
        MeleeRecover,
        RangedWindup,
        RangedRecover,
    }

    [Export] public float MeleeDamage { get; set; } = 20.0f;
    [Export] public float MeleeRange { get; set; } = 2.2f;
    [Export] public float ProjectileDamage { get; set; } = 16.0f;
    [Export] public float ProjectileSpeed { get; set; } = 7.5f;

    private readonly List<EnemyProjectile> _activeProjectiles = new();
    private State _state;
    private float _timer;
    private bool _nextAttackIsMelee = true;
    private MeshInstance3D _meleeTelegraph = null!;
    private MeshInstance3D _rangedTelegraph = null!;
    private MeshInstance3D _aimLine = null!;

    public override void _Ready()
    {
        base._Ready();
        Health.Died += CleanupProjectiles;
        _meleeTelegraph = GetNode<MeshInstance3D>("MeleeTelegraph");
        _rangedTelegraph = GetNode<MeshInstance3D>("RangedTelegraph");
        _aimLine = GetNode<MeshInstance3D>("AimLine");
        HideTelegraphs();
    }

    public override void _PhysicsProcess(double delta)
    {
        if (Health.IsDead)
        {
            return;
        }

        var frameSeconds = (float)delta;
        _timer -= frameSeconds;
        if (_state == State.RangedWindup)
        {
            UpdateAimLine();
        }
        if (_state is State.MeleeWindup or State.RangedWindup)
        {
            var pulse = 1.0f + (Mathf.Sin(_timer * 16.0f) * 0.1f);
            var telegraph = _state == State.MeleeWindup ? _meleeTelegraph : _rangedTelegraph;
            telegraph.Scale = new Vector3(pulse, 1.0f, pulse);
        }
        switch (_state)
        {
            case State.Chase:
                if (_nextAttackIsMelee && DistanceToPlayer() <= MeleeRange)
                {
                    Velocity = Vector3.Zero;
                    SetState(State.MeleeWindup, 0.7f);
                    break;
                }
                if (!_nextAttackIsMelee && DistanceToPlayer() <= 6.5f)
                {
                    Velocity = Vector3.Zero;
                    SetState(State.RangedWindup, 0.9f);
                    break;
                }
                var chaseDirection = GetChaseDirection(frameSeconds);
                FaceDirection(chaseDirection);
                Velocity = chaseDirection * MoveSpeed;
                VisualState.SetMoveSpeed(
                    MoveSpeed > 0.0f ? Mathf.Clamp(Velocity.Length() / MoveSpeed, 0.0f, 1.0f) : 0.0f);
                VisualState.SetState(Velocity.LengthSquared() > 0.0001f ? "move" : "idle", true);
                MoveAndSlide();
                break;
            case State.MeleeWindup when _timer <= 0.0f:
                BeginMeleeAttack(DirectionToPlayer());
                break;
            case State.MeleeActive when _timer <= 0.0f:
                AttackHitbox.Deactivate();
                SetState(State.MeleeRecover, 0.6f);
                break;
            case State.MeleeRecover when _timer <= 0.0f:
                _nextAttackIsMelee = false;
                SetState(State.Chase, 0.0f);
                break;
            case State.RangedWindup when _timer <= 0.0f:
                FireProjectile();
                SetState(State.RangedRecover, 1.0f);
                break;
            case State.RangedRecover when _timer <= 0.0f:
                _nextAttackIsMelee = true;
                SetState(State.Chase, 0.0f);
                break;
        }
    }

    internal void BeginMeleeAttackForDirectionForTest(Vector3 direction)
    {
        BeginMeleeAttack(direction);
    }

    private void BeginMeleeAttack(Vector3 direction)
    {
        direction = ResolvePlanarFacingDirection(direction);
        if (direction == Vector3.Zero)
        {
            direction = Vector3.Forward;
        }
        FaceDirection(direction);
        AttackHitbox.GlobalPosition = GlobalPosition + (direction * (MeleeRange * 0.5f));
        AttackHitbox.Activate(
            new DamageInfo(MeleeDamage, Faction.Enemy, direction, 0.0f, "boss_slash"),
            GlobalPosition,
            direction,
            MeleeRange,
            65.0f);
        Presentation.PlayEnemyAttack(false, true);
        SetState(State.MeleeActive, 0.12f);
    }

    private void FireProjectile()
    {
        FaceDirection(DirectionToPlayer());
        var projectile = new EnemyProjectile();
        var shape = new CollisionShape3D { Shape = new SphereShape3D { Radius = 0.26f } };
        projectile.AddChild(shape);
        GetParent().AddChild(projectile);
        projectile.GlobalPosition = ResolveProjectileOrigin();
        projectile.Initialize(DirectionToPlayer(), ProjectileSpeed, ProjectileDamage);
        _activeProjectiles.Add(projectile);
        VisualState.PlayOneShot("ranged_fire");
        Presentation.PlayEnemyAttack(true, true);
    }

    private void SetState(State state, float duration)
    {
        _state = state;
        _timer = duration;
        HideTelegraphs();
        if (state == State.MeleeWindup)
        {
            FaceDirection(DirectionToPlayer());
            _meleeTelegraph.Visible = true;
            Presentation.PlayEnemyWindup(false, true);
        }
        else if (state == State.RangedWindup)
        {
            FaceDirection(DirectionToPlayer());
            _rangedTelegraph.Visible = true;
            _aimLine.Visible = true;
            UpdateAimLine();
            Presentation.PlayEnemyWindup(true, true);
        }
        VisualState.SetMoveSpeed(0.0f);
        VisualState.SetState(
            state switch
            {
                State.MeleeWindup => "melee_windup",
                State.MeleeActive => "melee_attack",
                State.RangedWindup => "ranged_windup",
                State.Chase => "idle",
                _ => "idle",
            },
            state == State.Chase);
    }

    private void CleanupProjectiles()
    {
        foreach (var projectile in _activeProjectiles)
        {
            if (IsInstanceValid(projectile))
            {
                projectile.QueueFree();
            }
        }
        _activeProjectiles.Clear();
        HideTelegraphs();
    }

    private void HideTelegraphs()
    {
        if (_meleeTelegraph is not null)
        {
            _meleeTelegraph.Visible = false;
            _meleeTelegraph.Scale = Vector3.One;
        }
        if (_rangedTelegraph is not null)
        {
            _rangedTelegraph.Visible = false;
            _rangedTelegraph.Scale = Vector3.One;
        }
        if (_aimLine is not null)
        {
            _aimLine.Visible = false;
        }
    }

    private void UpdateAimLine()
    {
        FaceDirection(DirectionToPlayer());
        var target = Player.GlobalPosition;
        var origin = GlobalPosition;
        var direction = target - origin;
        direction.Y = 0.0f;
        var distance = Mathf.Max(0.1f, direction.Length());
        _aimLine.GlobalPosition = origin + (direction * 0.5f) + (Vector3.Down * 0.95f);
        _aimLine.Scale = new Vector3(1.0f, 1.0f, distance);
        _aimLine.LookAt(target + (Vector3.Down * 0.95f), Vector3.Up);
    }
}
