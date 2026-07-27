using Godot;
using ShiftingArena.Combat;

namespace ShiftingArena.Enemies;

public partial class ChaserEnemy : EnemyBase
{
    private enum State
    {
        Chase,
        Windup,
        Active,
        Recover,
    }

    [Export] public bool TeachingSweep { get; set; }
    [Export] public float Damage { get; set; } = 16.0f;

    private State _state;
    private float _timer;
    private MeshInstance3D _telegraph = null!;

    public override void _Ready()
    {
        base._Ready();
        _telegraph = GetNode<MeshInstance3D>("Telegraph");
        _telegraph.Visible = false;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (Health.IsDead)
        {
            return;
        }

        var frameSeconds = (float)delta;
        _timer -= frameSeconds;
        if (_state == State.Windup)
        {
            var pulse = 1.0f + (Mathf.Sin(_timer * 18.0f) * 0.08f);
            _telegraph.Scale = new Vector3(pulse, 1.0f, pulse);
        }
        switch (_state)
        {
            case State.Chase:
                var attackRange = TeachingSweep ? 3.0f : 1.65f;
                if (DistanceToPlayer() <= attackRange)
                {
                    SetState(State.Windup, TeachingSweep ? 1.0f : 0.5f);
                    break;
                }
                Velocity = GetChaseDirection(frameSeconds) * MoveSpeed;
                MoveAndSlide();
                break;
            case State.Windup when _timer <= 0.0f:
                BeginAttack();
                break;
            case State.Active when _timer <= 0.0f:
                AttackHitbox.Deactivate();
                SetState(State.Recover, TeachingSweep ? 0.9f : 0.65f);
                break;
            case State.Recover when _timer <= 0.0f:
                SetState(State.Chase, 0.0f);
                break;
        }
    }

    private void BeginAttack()
    {
        var direction = DirectionToPlayer();
        var range = TeachingSweep ? 3.2f : 1.9f;
        AttackHitbox.GlobalPosition = GlobalPosition + (direction * (range * 0.5f));
        AttackHitbox.Activate(
            new DamageInfo(Damage, Faction.Enemy, direction, 0.0f,
                TeachingSweep ? "teaching_sweep" : "chaser_slash"),
            GlobalPosition,
            direction,
            range,
            TeachingSweep ? 105.0f : 60.0f);
        Presentation.PlayEnemyAttack(false, false);
        SetState(State.Active, 0.1f);
    }

    private void SetState(State state, float duration)
    {
        _state = state;
        _timer = duration;
        Velocity = Vector3.Zero;
        _telegraph.Visible = state == State.Windup;
        if (state == State.Windup)
        {
            _telegraph.Scale = TeachingSweep
                ? new Vector3(1.65f, 1.0f, 1.65f)
                : Vector3.One;
            Presentation.PlayEnemyWindup(false, false);
        }
        VisualRoot.Scale = state == State.Windup
            ? new Vector3(1.3f, 0.72f, 1.3f)
            : Vector3.One;
    }
}
