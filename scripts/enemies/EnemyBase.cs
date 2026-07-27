using Godot;
using ShiftingArena.Combat;
using ShiftingArena.Presentation;

namespace ShiftingArena.Enemies;

public enum EnemyResolution
{
    Killed,
    RecoveryAborted,
}

public abstract partial class EnemyBase : CharacterBody3D
{
    [Signal]
    public delegate void ResolvedEventHandler(int slotId, int resolution);

    [Export] public float MoveSpeed { get; set; } = 3.2f;
    [Export] public float StallTimeoutSeconds { get; set; } = 8.0f;

    public int SlotId { get; set; }
    public HealthComponent Health { get; private set; } = null!;

    protected Node3D Player { get; private set; } = null!;
    protected NavigationAgent3D Agent { get; private set; } = null!;
    protected Hitbox3D AttackHitbox { get; private set; } = null!;
    protected Node3D VisualRoot { get; private set; } = null!;
    protected PresentationDirector Presentation { get; private set; } = null!;

    private Vector3 _recoveryPoint;
    private float _bestDistance = float.PositiveInfinity;
    private float _stalledSeconds;
    private float _pathRefresh;
    private int _warmupFrames = 2;
    private bool _resolved;
    private bool _recoveredOnce;

    public override void _Ready()
    {
        Player = GetNode<Node3D>("../../Player");
        Agent = GetNode<NavigationAgent3D>("NavigationAgent3D");
        Health = GetNode<HealthComponent>("Health");
        AttackHitbox = GetNode<Hitbox3D>("AttackHitbox");
        VisualRoot = GetNode<Node3D>("VisualRoot");
        Presentation = GetNode<PresentationDirector>("../../PresentationDirector");
        _recoveryPoint = GetNode<Marker3D>("../../RecoveryPoint").GlobalPosition;
        Health.Died += OnDied;
    }

    protected Vector3 GetChaseDirection(float delta)
    {
        if (_warmupFrames > 0)
        {
            _warmupFrames--;
            return Vector3.Zero;
        }

        _pathRefresh -= delta;
        if (_pathRefresh <= 0.0f)
        {
            Agent.TargetPosition = Player.GlobalPosition;
            _pathRefresh = 0.25f;
        }

        var next = Agent.GetNextPathPosition();
        var direction = next - GlobalPosition;
        direction.Y = 0.0f;
        if (direction.LengthSquared() <= 0.01f)
        {
            direction = Player.GlobalPosition - GlobalPosition;
            direction.Y = 0.0f;
        }

        TrackNavigationHealth(delta);
        return direction.LengthSquared() > 0.0001f ? direction.Normalized() : Vector3.Zero;
    }

    protected Vector3 DirectionToPlayer()
    {
        var direction = Player.GlobalPosition - GlobalPosition;
        direction.Y = 0.0f;
        return direction.LengthSquared() > 0.0001f ? direction.Normalized() : Vector3.Forward;
    }

    protected float DistanceToPlayer()
    {
        return GlobalPosition.DistanceTo(Player.GlobalPosition);
    }

    protected void Resolve(EnemyResolution resolution)
    {
        if (_resolved)
        {
            return;
        }

        _resolved = true;
        AttackHitbox.Deactivate();
        EmitSignal(SignalName.Resolved, SlotId, (int)resolution);
        QueueFree();
    }

    private void TrackNavigationHealth(float delta)
    {
        var distance = DistanceToPlayer();
        if (distance < _bestDistance - 0.25f)
        {
            _bestDistance = distance;
            _stalledSeconds = 0.0f;
            return;
        }

        _stalledSeconds += delta;
        if (_stalledSeconds < StallTimeoutSeconds)
        {
            return;
        }

        _stalledSeconds = 0.0f;
        _bestDistance = float.PositiveInfinity;
        if (!_recoveredOnce)
        {
            _recoveredOnce = true;
            GlobalPosition = _recoveryPoint;
            Agent.TargetPosition = Player.GlobalPosition;
            return;
        }

        GD.PushWarning($"Enemy slot {SlotId} aborted after one navigation recovery.");
        Resolve(EnemyResolution.RecoveryAborted);
    }

    private void OnDied()
    {
        Resolve(EnemyResolution.Killed);
    }
}
