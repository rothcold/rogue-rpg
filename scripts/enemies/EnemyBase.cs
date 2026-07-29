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
    [Export(PropertyHint.Range, "0,2,0.05")]
    public float DeathHoldSeconds { get; set; } = 0.5f;

    public int SlotId { get; set; }
    public HealthComponent Health { get; private set; } = null!;
    internal int MissingWeaponTipFallbackCount { get; private set; }

    protected Node3D Player { get; private set; } = null!;
    protected NavigationAgent3D Agent { get; private set; } = null!;
    protected Hitbox3D AttackHitbox { get; private set; } = null!;
    protected Node3D VisualRoot { get; private set; } = null!;
    protected VisualStateDriver VisualState { get; private set; } = null!;
    protected PresentationDirector Presentation { get; private set; } = null!;

    private Vector3 _recoveryPoint;
    private float _bestDistance = float.PositiveInfinity;
    private float _stalledSeconds;
    private float _pathRefresh;
    private int _warmupFrames = 2;
    private bool _resolved;
    private bool _recoveredOnce;
    private bool _warnedMissingWeaponTipSocket;
    private float _lastHealth;

    public override void _Ready()
    {
        Player = GetNode<Node3D>("../../Player");
        Agent = GetNode<NavigationAgent3D>("NavigationAgent3D");
        Health = GetNode<HealthComponent>("Health");
        AttackHitbox = GetNode<Hitbox3D>("AttackHitbox");
        VisualRoot = GetNode<Node3D>("VisualRoot");
        VisualState = GetNode<VisualStateDriver>("VisualStateDriver");
        Presentation = GetNode<PresentationDirector>("../../PresentationDirector");
        _recoveryPoint = GetNode<Marker3D>("../../RecoveryPoint").GlobalPosition;
        _lastHealth = Health.CurrentHealth;
        Health.HealthChanged += OnHealthChanged;
        Health.Died += OnDied;
        VisualState.SetState("idle", true);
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

    protected void FaceDirection(Vector3 direction)
    {
        direction = ResolvePlanarFacingDirection(direction);
        if (direction == Vector3.Zero)
        {
            return;
        }

        VisualRoot.LookAt(VisualRoot.GlobalPosition + direction, Vector3.Up);
    }

    internal void FaceDirectionForTest(Vector3 direction)
    {
        FaceDirection(direction);
    }

    internal static Vector3 ResolvePlanarFacingDirection(Vector3 direction)
    {
        direction.Y = 0.0f;
        return direction.LengthSquared() > 0.0001f ? direction.Normalized() : Vector3.Zero;
    }

    protected Vector3 ResolveProjectileOrigin()
    {
        var socket = VisualRoot.GetNodeOrNull<Node3D>("WeaponTipSocket");
        if (socket is not null)
        {
            return socket.GlobalPosition;
        }

        if (!_warnedMissingWeaponTipSocket)
        {
            _warnedMissingWeaponTipSocket = true;
            MissingWeaponTipFallbackCount++;
            GD.PushWarning(
                $"{Name} is missing VisualRoot/WeaponTipSocket; using the graybox projectile origin fallback.");
        }
        return GlobalPosition + Vector3.Up * 0.2f;
    }

    internal Vector3 ResolveProjectileOriginForTest()
    {
        return ResolveProjectileOrigin();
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
        if (resolution == EnemyResolution.Killed && DeathHoldSeconds > 0.0f)
        {
            CollisionLayer = 0;
            CollisionMask = 0;
            var timer = GetTree().CreateTimer(DeathHoldSeconds);
            timer.Timeout += QueueFreeAfterDeathHold;
            return;
        }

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
        VisualState.SetState("death", false);
        Resolve(EnemyResolution.Killed);
    }

    private void OnHealthChanged(float currentHealth, float maxHealth)
    {
        if (currentHealth < _lastHealth && currentHealth > 0.0f)
        {
            VisualState.PlayHitReactionFlash();
        }
        _lastHealth = currentHealth;
    }

    private void QueueFreeAfterDeathHold()
    {
        if (IsInsideTree())
        {
            QueueFree();
        }
    }
}
