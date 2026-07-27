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
                Velocity = GetChaseDirection(frameSeconds) * MoveSpeed;
                MoveAndSlide();
                break;
            case State.MeleeWindup when _timer <= 0.0f:
                BeginMeleeAttack();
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

    private void BeginMeleeAttack()
    {
        var direction = DirectionToPlayer();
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
        var projectile = new EnemyProjectile();
        var shape = new CollisionShape3D { Shape = new SphereShape3D { Radius = 0.26f } };
        projectile.AddChild(shape);
        GetParent().AddChild(projectile);
        projectile.GlobalPosition = GlobalPosition + Vector3.Up * 0.2f;
        projectile.Initialize(DirectionToPlayer(), ProjectileSpeed, ProjectileDamage);
        _activeProjectiles.Add(projectile);
        Presentation.PlayEnemyAttack(true, true);
    }

    private void SetState(State state, float duration)
    {
        _state = state;
        _timer = duration;
        HideTelegraphs();
        if (state == State.MeleeWindup)
        {
            _meleeTelegraph.Visible = true;
            Presentation.PlayEnemyWindup(false, true);
        }
        else if (state == State.RangedWindup)
        {
            _rangedTelegraph.Visible = true;
            _aimLine.Visible = true;
            UpdateAimLine();
            Presentation.PlayEnemyWindup(true, true);
        }
        VisualRoot.Scale = state switch
        {
            State.MeleeWindup => new Vector3(1.35f, 0.7f, 1.35f),
            State.RangedWindup => new Vector3(0.75f, 1.4f, 0.75f),
            _ => Vector3.One,
        };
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
