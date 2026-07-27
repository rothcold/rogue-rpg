using Godot;
using System;
using ShiftingArena.Combat;
using ShiftingArena.Run;

namespace ShiftingArena.Enemies;

public partial class TrainingDummy : CharacterBody3D
{
    private enum DummyState
    {
        Idle,
        Windup,
        Active,
        Recover,
        Dead,
    }

    [Export] public float AttackRange { get; set; } = 2.25f;
    [Export] public float WindupSeconds { get; set; } = 0.65f;
    [Export] public float ActiveSeconds { get; set; } = 0.1f;
    [Export] public float RecoverSeconds { get; set; } = 0.8f;
    [Export] public float Damage { get; set; } = 18.0f;
    [Export] public bool ActiveInNormalRuns { get; set; }

    private HealthComponent _health = null!;
    private Hurtbox3D _hurtbox = null!;
    private Hitbox3D _hitbox = null!;
    private Node3D _visualRoot = null!;
    private Node3D _player = null!;
    private RunController _runController = null!;
    private DummyState _state;
    private float _stateTime;

    public override void _Ready()
    {
        _health = GetNode<HealthComponent>("Health");
        _hurtbox = GetNode<Hurtbox3D>("Hurtbox");
        _hitbox = GetNode<Hitbox3D>("AttackHitbox");
        _visualRoot = GetNode<Node3D>("VisualRoot");
        _player = GetNode<Node3D>("../Player");
        _runController = GetNode<RunController>("../RunController");
        _health.Died += OnDied;
        if (!ActiveInNormalRuns &&
            !Array.Exists(OS.GetCmdlineUserArgs(), value => value == "--t3-combat-smoke"))
        {
            SetActive(false);
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_state == DummyState.Dead || !_runController.IsGameplayActive)
        {
            return;
        }

        _stateTime -= (float)delta;
        switch (_state)
        {
            case DummyState.Idle:
                if (GlobalPosition.DistanceTo(_player.GlobalPosition) <= AttackRange)
                {
                    SetState(DummyState.Windup, WindupSeconds);
                }
                break;
            case DummyState.Windup when _stateTime <= 0.0f:
                BeginAttack();
                break;
            case DummyState.Active when _stateTime <= 0.0f:
                _hitbox.Deactivate();
                SetState(DummyState.Recover, RecoverSeconds);
                break;
            case DummyState.Recover when _stateTime <= 0.0f:
                SetState(DummyState.Idle, 0.0f);
                break;
        }
    }

    private void BeginAttack()
    {
        var direction = _player.GlobalPosition - GlobalPosition;
        direction.Y = 0.0f;
        direction = direction.LengthSquared() > 0.0001f ? direction.Normalized() : Vector3.Forward;
        _hitbox.GlobalPosition = GlobalPosition + (direction * 0.8f);
        _hitbox.Activate(
            new DamageInfo(Damage, Faction.Enemy, direction, 0.0f, "training_sweep"),
            GlobalPosition,
            direction,
            AttackRange,
            65.0f);
        SetState(DummyState.Active, ActiveSeconds);
    }

    private void SetState(DummyState state, float duration)
    {
        _state = state;
        _stateTime = duration;
        _visualRoot.Scale = state == DummyState.Windup
            ? new Vector3(1.25f, 0.8f, 1.25f)
            : Vector3.One;
    }

    private void OnDied()
    {
        _state = DummyState.Dead;
        _hitbox.Deactivate();
        _hurtbox.SetDeferred(Area3D.PropertyName.Monitorable, false);
        _visualRoot.Visible = false;
    }

    internal void ActivateForTest()
    {
        _health.ResetHealth();
        SetActive(true);
    }

    private void SetActive(bool active)
    {
        SetPhysicsProcess(active);
        _visualRoot.Visible = active;
        CollisionLayer = active ? 4u : 0u;
        CollisionMask = active ? 3u : 0u;
        _hurtbox.SetDeferred(Area3D.PropertyName.Monitorable, active);
    }
}
