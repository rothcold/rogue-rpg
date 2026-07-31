using Godot;

namespace ShiftingArena.Enemies;

public partial class ShooterEnemy : EnemyBase
{
    private enum State
    {
        Reposition,
        Windup,
        Recover,
    }

    [Export] public float ProjectileDamage { get; set; } = 14.0f;
    [Export] public float ProjectileSpeed { get; set; } = 8.0f;

    private State _state;
    private float _timer = 0.5f;
    private MeshInstance3D _telegraph = null!;
    private MeshInstance3D _aimLine = null!;
    internal Vector3 LastProjectileSpawnPositionForTest { get; private set; }

    public override void _Ready()
    {
        base._Ready();
        _telegraph = GetNode<MeshInstance3D>("Telegraph");
        _aimLine = GetNode<MeshInstance3D>("AimLine");
        _telegraph.Visible = false;
        _aimLine.Visible = false;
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
            UpdateAimLine();
            var pulse = 0.9f + (Mathf.Sin(_timer * 22.0f) * 0.12f);
            _telegraph.Scale = new Vector3(pulse, 1.0f, pulse);
        }
        switch (_state)
        {
            case State.Reposition:
                if (DistanceToPlayer() > 5.5f)
                {
                    var chaseDirection = GetChaseDirection(frameSeconds);
                    FaceDirection(chaseDirection);
                    Velocity = chaseDirection * (MoveSpeed * 0.75f);
                    VisualState.SetMoveSpeed(0.75f);
                    VisualState.SetState("move", true);
                    MoveAndSlide();
                }
                else
                {
                    Velocity = Vector3.Zero;
                    FaceDirection(DirectionToPlayer());
                    VisualState.SetMoveSpeed(0.0f);
                    VisualState.SetState("idle", true);
                }
                if (_timer <= 0.0f)
                {
                    SetState(State.Windup, 0.8f);
                }
                break;
            case State.Windup when _timer <= 0.0f:
                Fire();
                SetState(State.Recover, 1.1f);
                break;
            case State.Recover when _timer <= 0.0f:
                SetState(State.Reposition, 0.4f);
                break;
        }
    }

    private void Fire()
    {
        FaceDirection(DirectionToPlayer());
        var projectile = new EnemyProjectile();
        var shape = new CollisionShape3D
        {
            Shape = new SphereShape3D { Radius = 0.22f },
        };
        projectile.AddChild(shape);
        GetParent().AddChild(projectile);
        projectile.GlobalPosition = ResolveProjectileOrigin();
        LastProjectileSpawnPositionForTest = projectile.GlobalPosition;
        projectile.Initialize(DirectionToPlayer(), ProjectileSpeed, ProjectileDamage);
        VisualState.PlayOneShot("fire");
        Presentation.PlayEnemyAttack(true, false);
    }

    internal void FireForTest()
    {
        Fire();
    }

    private void SetState(State state, float duration)
    {
        _state = state;
        _timer = duration;
        _telegraph.Visible = state == State.Windup;
        _aimLine.Visible = state == State.Windup;
        if (state == State.Windup)
        {
            FaceDirection(DirectionToPlayer());
            UpdateAimLine();
            Presentation.PlayEnemyWindup(true, false);
        }
        VisualState.SetMoveSpeed(0.0f);
        VisualState.SetState(
            state == State.Windup ? "aim" : "idle",
            state != State.Windup);
    }

    private void UpdateAimLine()
    {
        FaceDirection(DirectionToPlayer());
        var target = Player.GlobalPosition;
        var origin = GlobalPosition;
        var direction = target - origin;
        direction.Y = 0.0f;
        var distance = Mathf.Max(0.1f, direction.Length());
        _aimLine.GlobalPosition = origin + (direction * 0.5f) + (Vector3.Down * 0.65f);
        _aimLine.Scale = new Vector3(1.0f, 1.0f, distance);
        _aimLine.LookAt(target + (Vector3.Down * 0.65f), Vector3.Up);
    }
}
