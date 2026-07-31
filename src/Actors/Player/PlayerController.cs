using System;
using Godot;
using ShiftingArena.Autoload;
using ShiftingArena.Combat;
using ShiftingArena.Presentation;
using ShiftingArena.Run;
using ShiftingArena.Utilities;

namespace ShiftingArena.Actors.Player;

public partial class PlayerController : CharacterBody3D
{
    public enum PlayerState
    {
        Move,
        AttackWindup,
        AttackActive,
        AttackRecovery,
        Roll,
        Hurt,
        Dead,
    }

    [Export] public float MoveSpeed { get; set; } = 6.0f;
    [Export] public float AttackDamage { get; set; } = 20.0f;
    [Export] public float AttackRange { get; set; } = 2.6f;
    [Export] public float AttackHalfAngleDegrees { get; set; } = 55.0f;
    [Export] public float AttackWindupSeconds { get; set; } = 0.12f;
    [Export] public float AttackActiveSeconds { get; set; } = 0.1f;
    [Export] public float AttackRecoverySeconds { get; set; } = 0.28f;
    [Export] public float RollSpeed { get; set; } = 12.0f;
    [Export] public float RollDurationSeconds { get; set; } = 0.42f;
    [Export] public float RollCooldownSeconds { get; set; } = 0.75f;

    private Camera3D _camera = null!;
    private Node3D _visualRoot = null!;
    private VisualStateDriver _visualState = null!;
    private Node3D _attackVisual = null!;
    private InputDeviceManager _deviceManager = null!;
    private RunController _runController = null!;
    private HealthComponent _health = null!;
    private Hurtbox3D _hurtbox = null!;
    private Hitbox3D _attackHitbox = null!;
    private Label _deviceLabel = null!;
    private Label _aimLabel = null!;
    private Label _healthLabel = null!;
    private ProgressBar _healthBar = null!;
    private Label _mutationLabel = null!;
    private MutationDefinition[] _mutations = [];
    private MutationDefinition? _selectedDefinition;
    private PresentationDirector _presentation = null!;
    private Node3D _slashVisual = null!;
    private Node3D _pierceVisual = null!;
    private Node3D _aftershockVisual = null!;
    private Vector3 _lastAimDirection = Vector3.Forward;
    private Vector3 _attackDirection = Vector3.Forward;
    private Vector3 _rollDirection;
    private float _stateTime;
    private float _rollElapsed;
    private float _rollCooldown;
    private float _lastHealth;
    private float _whirlDelayRemaining;
    private float _secondaryHitboxActiveRemaining;
    private uint _normalCollisionMask;

    public PlayerState State { get; private set; } = PlayerState.Move;
    public Vector3 LastAimDirection => _lastAimDirection;
    public MutationId SelectedMutation { get; private set; } = MutationId.None;
    internal int WhirlSecondPassCount { get; private set; }
    internal int AftershockTriggerCount { get; private set; }

    internal static bool IsRollInvulnerableAt(float elapsedSeconds)
    {
        return elapsedSeconds >= 0.06f && elapsedSeconds <= 0.30f;
    }

    internal static Vector3 ResolveFacingDirectionForState(
        PlayerState state,
        Vector3 liveAimDirection,
        Vector3 attackDirection,
        Vector3 rollDirection)
    {
        return state switch
        {
            PlayerState.AttackWindup or PlayerState.AttackActive or PlayerState.AttackRecovery =>
                attackDirection,
            PlayerState.Roll => rollDirection,
            _ => liveAimDirection,
        };
    }

    public override void _Ready()
    {
        _camera = GetNode<Camera3D>("../CameraRig/Camera3D");
        _visualRoot = GetNode<Node3D>("VisualRoot");
        _visualState = GetNode<VisualStateDriver>("VisualStateDriver");
        _attackVisual = GetNode<Node3D>("AttackVisual");
        _slashVisual = GetNode<Node3D>("AttackVisual/Slash");
        _pierceVisual = GetNode<Node3D>("AttackVisual/Pierce");
        _aftershockVisual = GetNode<Node3D>("AttackVisual/Aftershock");
        _presentation = GetNode<PresentationDirector>("../PresentationDirector");
        _deviceManager = GetNode<InputDeviceManager>("../InputDeviceManager");
        _runController = GetNode<RunController>("../RunController");
        _health = GetNode<HealthComponent>("Health");
        _hurtbox = GetNode<Hurtbox3D>("Hurtbox");
        _attackHitbox = GetNode<Hitbox3D>("AttackHitbox");
        _deviceLabel = GetNode<Label>("../HUD/ContextHUD/Device");
        _aimLabel = GetNode<Label>("../HUD/DebugPanel/Aim");
        _healthLabel = GetNode<Label>("../HUD/CombatHUD/HealthText");
        _healthBar = GetNode<ProgressBar>("../HUD/CombatHUD/HealthBar");
        _mutationLabel = GetNode<Label>("../HUD/ContextHUD/Mutation");
        _mutations = MutationCatalog.LoadOrdered();
        _health.HealthChanged += OnHealthChanged;
        _health.Died += OnDied;
        _attackHitbox.HitConfirmed += OnHitConfirmed;
        _normalCollisionMask = CollisionMask;
        _lastHealth = _health.CurrentHealth;
        UpdateHealthHud(_health.CurrentHealth, _health.MaxHealth);
        UpdateMutationHud();
        UpdateMutationParts();
        _visualState.SetState("idle", true);
    }

    public void SetMutation(MutationId id)
    {
        SelectedMutation = id;
        _selectedDefinition = Array.Find(_mutations, definition => definition.Id == id);
        UpdateMutationHud();
        UpdateMutationParts();
        if (id != MutationId.None)
        {
            _presentation.PlayMutationSelected();
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        UpdateDebugHud();
        if (!_runController.IsGameplayActive || State == PlayerState.Dead)
        {
            Velocity = Vector3.Zero;
            return;
        }

        var frameSeconds = (float)delta;
        _rollCooldown = Mathf.Max(0.0f, _rollCooldown - frameSeconds);
        var moveInput = InputMath.NormalizeMovement(Input.GetVector(
            "move_left", "move_right", "move_up", "move_down"));
        var moveDirection = InputMath.CameraRelativeDirection(moveInput, _camera.GlobalBasis);
        var aimDirection = ResolveAimDirection();
        if (aimDirection.LengthSquared() > 0.0001f)
        {
            _lastAimDirection = aimDirection.Normalized();
        }
        FaceVisual(ResolveFacingDirectionForState(
            State,
            _lastAimDirection,
            _attackDirection,
            _rollDirection));

        switch (State)
        {
            case PlayerState.Move:
                ProcessMove(moveDirection);
                break;
            case PlayerState.AttackWindup:
                ProcessAttackWindup(frameSeconds, moveDirection);
                break;
            case PlayerState.AttackActive:
                ProcessTimedAttackState(frameSeconds, PlayerState.AttackRecovery, AttackRecoverySeconds);
                break;
            case PlayerState.AttackRecovery:
                ProcessTimedAttackState(frameSeconds, PlayerState.Move, 0.0f);
                break;
            case PlayerState.Roll:
                ProcessRoll(frameSeconds);
                break;
            case PlayerState.Hurt:
                ProcessHurt(frameSeconds);
                break;
        }

        ProcessMutationTimers(frameSeconds);
    }

    internal bool BeginAttackForDirection(Vector3 direction)
    {
        if (State != PlayerState.Move || direction.LengthSquared() <= 0.0001f)
        {
            return false;
        }

        _lastAimDirection = new Vector3(direction.X, 0.0f, direction.Z).Normalized();
        _attackDirection = _lastAimDirection;
        State = PlayerState.AttackWindup;
        _stateTime = AttackWindupSeconds;
        Velocity = Vector3.Zero;
        FaceVisual(_attackDirection);
        _visualState.SetState(
            SelectedMutation == MutationId.Piercing ? "attack_piercing" : "attack",
            false);
        _presentation.PlayPlayerAttack(SelectedMutation == MutationId.Piercing);
        return true;
    }

    internal bool BeginRollForDirection(Vector3 direction)
    {
        if (_rollCooldown > 0.0f ||
            State is PlayerState.AttackActive or PlayerState.AttackRecovery or
                PlayerState.Hurt or PlayerState.Dead)
        {
            return false;
        }

        _attackHitbox.Deactivate();
        _attackVisual.Visible = false;
        _rollDirection = direction.LengthSquared() > 0.0001f
            ? new Vector3(direction.X, 0.0f, direction.Z).Normalized()
            : _lastAimDirection;
        _rollElapsed = 0.0f;
        _rollCooldown = RollCooldownSeconds;
        CollisionMask = 1;
        State = PlayerState.Roll;
        FaceVisual(_rollDirection);
        _visualState.SetState("roll", false);
        _presentation.PlayRoll();
        return true;
    }

    private void ProcessMove(Vector3 moveDirection)
    {
        var normalizedSpeed = MoveSpeed > 0.0f
            ? Mathf.Clamp(Velocity.Length() / MoveSpeed, 0.0f, 1.0f)
            : 0.0f;
        _visualState.SetDirectionalMovement(moveDirection, _lastAimDirection, normalizedSpeed);
        _visualState.SetState(
            moveDirection.LengthSquared() > 0.0001f ? "move" : "idle",
            true);

        if (Input.IsActionJustPressed("primary_attack"))
        {
            BeginAttackForDirection(_lastAimDirection);
            return;
        }

        if (Input.IsActionJustPressed("roll") && BeginRollForDirection(moveDirection))
        {
            return;
        }

        Velocity = moveDirection * MoveSpeed;
        MoveAndSlide();
        _visualState.SetDirectionalMovement(
            moveDirection,
            _lastAimDirection,
            moveDirection.Length());
    }

    private void ProcessAttackWindup(float delta, Vector3 moveDirection)
    {
        Velocity = Vector3.Zero;
        if (Input.IsActionJustPressed("roll") && BeginRollForDirection(moveDirection))
        {
            return;
        }

        _stateTime -= delta;
        if (_stateTime > 0.0f)
        {
            return;
        }

        State = PlayerState.AttackActive;
        _stateTime = AttackActiveSeconds;
        var damage = new DamageInfo(AttackDamage, Faction.Player, _attackDirection, 0.0f, "basic_slash");
        if (SelectedMutation == MutationId.Piercing && _selectedDefinition is not null)
        {
            _attackHitbox.GlobalPosition = GlobalPosition + (_attackDirection * (_selectedDefinition.BoxLength * 0.5f));
            _attackHitbox.ActivateBox(
                damage,
                GlobalPosition,
                _attackDirection,
                _selectedDefinition.BoxLength,
                _selectedDefinition.BoxWidth);
        }
        else
        {
            _attackHitbox.GlobalPosition = GlobalPosition + (_attackDirection * (AttackRange * 0.5f));
            _attackHitbox.Activate(damage, GlobalPosition, _attackDirection, AttackRange, AttackHalfAngleDegrees);
        }
        _attackVisual.GlobalPosition = _attackHitbox.GlobalPosition;
        _attackVisual.LookAt(_attackVisual.GlobalPosition + _attackDirection, Vector3.Up);
        ShowAttackVisual(SelectedMutation == MutationId.Piercing ? _pierceVisual : _slashVisual);
    }

    private void ProcessTimedAttackState(float delta, PlayerState nextState, float nextDuration)
    {
        Velocity = Vector3.Zero;
        _stateTime -= delta;
        if (_stateTime > 0.0f)
        {
            return;
        }

        if (State == PlayerState.AttackActive)
        {
            _attackHitbox.Deactivate();
            _attackVisual.Visible = false;
            if (SelectedMutation == MutationId.WhirlingBlade && _selectedDefinition is not null)
            {
                _whirlDelayRemaining = _selectedDefinition.SecondaryDelaySeconds;
            }
        }

        State = nextState;
        _stateTime = nextDuration;
        if (nextState == PlayerState.Move)
        {
            _visualState.SetState("idle", true);
        }
    }

    private void ProcessRoll(float delta)
    {
        _rollElapsed += delta;
        _hurtbox.IsInvulnerable = IsRollInvulnerableAt(_rollElapsed);
        Velocity = _rollDirection * RollSpeed;
        MoveAndSlide();
        if (_rollElapsed < RollDurationSeconds)
        {
            return;
        }

        _hurtbox.IsInvulnerable = false;
        CollisionMask = _normalCollisionMask;
        Velocity = Vector3.Zero;
        State = PlayerState.Move;
        _visualState.SetState("idle", true);
        TriggerAftershockIfSelected();
    }

    private void ProcessHurt(float delta)
    {
        Velocity = Vector3.Zero;
        _stateTime -= delta;
        _visualRoot.Visible = ((int)(_stateTime * 30.0f) & 1) == 0;
        if (_stateTime > 0.0f)
        {
            return;
        }

        _visualRoot.Visible = true;
        State = PlayerState.Move;
    }

    private Vector3 ResolveAimDirection()
    {
        var stick = Input.GetVector("aim_left", "aim_right", "aim_up", "aim_down");
        if (_deviceManager.ActiveDevice != InputDeviceManager.DeviceKind.KeyboardMouse &&
            InputMath.IsValidStickInput(stick))
        {
            return InputMath.CameraRelativeDirection(stick.Normalized(), _camera.GlobalBasis);
        }

        if (_deviceManager.ActiveDevice == InputDeviceManager.DeviceKind.KeyboardMouse)
        {
            var mouse = GetViewport().GetMousePosition();
            var origin = _camera.ProjectRayOrigin(mouse);
            var direction = _camera.ProjectRayNormal(mouse);
            if (InputMath.TryIntersectHorizontalPlane(origin, direction, GlobalPosition.Y, out var point))
            {
                return new Vector3(point.X - GlobalPosition.X, 0.0f, point.Z - GlobalPosition.Z);
            }
        }

        return _lastAimDirection;
    }

    private void OnHealthChanged(float currentHealth, float maxHealth)
    {
        UpdateHealthHud(currentHealth, maxHealth);
        if (currentHealth < _lastHealth && currentHealth > 0.0f && State != PlayerState.Roll)
        {
            _attackHitbox.Deactivate();
            _attackVisual.Visible = false;
            State = PlayerState.Hurt;
            _stateTime = 0.15f;
            _visualState.SetState("hurt", false);
            _presentation.PlayPlayerHurt();
        }
        _lastHealth = currentHealth;
    }

    private void OnDied()
    {
        State = PlayerState.Dead;
        Velocity = Vector3.Zero;
        _hurtbox.IsInvulnerable = false;
        _attackHitbox.Deactivate();
        _attackVisual.Visible = false;
        _visualRoot.Visible = true;
        _visualState.SetState("death", false);
        _presentation.PlayPlayerHurt();
        _runController.RequestPlayerDefeated();
    }

    private void UpdateHealthHud(float currentHealth, float maxHealth)
    {
        _healthBar.MaxValue = maxHealth;
        _healthBar.Value = currentHealth;
        _healthLabel.Text = $"HP {Mathf.CeilToInt(currentHealth)} / {Mathf.CeilToInt(maxHealth)}";
    }

    private void UpdateMutationHud()
    {
        _mutationLabel.Text = _selectedDefinition is not null
            ? $"MUTATION · {_selectedDefinition.DisplayName.ToUpperInvariant()}"
            : "MUTATION · NONE";
    }

    private void ProcessMutationTimers(float delta)
    {
        if (_whirlDelayRemaining > 0.0f)
        {
            _whirlDelayRemaining -= delta;
            if (_whirlDelayRemaining <= 0.0f)
            {
                FireWhirlSecondPass();
            }
        }

        if (_secondaryHitboxActiveRemaining > 0.0f)
        {
            _secondaryHitboxActiveRemaining -= delta;
            if (_secondaryHitboxActiveRemaining <= 0.0f)
            {
                _attackHitbox.Deactivate();
                _attackVisual.Visible = false;
            }
        }
    }

    private void FireWhirlSecondPass()
    {
        _whirlDelayRemaining = 0.0f;
        if (_selectedDefinition is null)
        {
            return;
        }

        var damage = new DamageInfo(
            AttackDamage * _selectedDefinition.DamageMultiplier,
            Faction.Player,
            _attackDirection,
            0.0f,
            "whirl_second_pass");
        _attackHitbox.GlobalPosition = GlobalPosition + (_attackDirection * (AttackRange * 0.5f));
        _attackHitbox.Activate(damage, GlobalPosition, _attackDirection, AttackRange, AttackHalfAngleDegrees);
        _secondaryHitboxActiveRemaining = _selectedDefinition.EffectDurationSeconds;
        _attackVisual.GlobalPosition = _attackHitbox.GlobalPosition;
        _attackVisual.LookAt(_attackVisual.GlobalPosition + _attackDirection, Vector3.Up);
        ShowAttackVisual(_slashVisual);
        _visualState.PlayOneShot("whirl_second_hit");
        _presentation.PlayWhirl();
        WhirlSecondPassCount++;
    }

    private void TriggerAftershockIfSelected()
    {
        if (SelectedMutation != MutationId.Aftershock || _selectedDefinition is null)
        {
            return;
        }

        var damage = new DamageInfo(
            AttackDamage * _selectedDefinition.DamageMultiplier,
            Faction.Player,
            Vector3.Forward,
            0.0f,
            "aftershock");
        _attackHitbox.GlobalPosition = GlobalPosition;
        _attackHitbox.Activate(damage, GlobalPosition, Vector3.Forward, _selectedDefinition.EffectRadius, 180.0f);
        _secondaryHitboxActiveRemaining = _selectedDefinition.EffectDurationSeconds;
        _attackVisual.GlobalPosition = GlobalPosition + (Vector3.Down * 0.65f);
        _attackVisual.Rotation = Vector3.Zero;
        ShowAttackVisual(_aftershockVisual);
        _visualState.PlayOneShot("aftershock_burst");
        _presentation.PlayAftershock();
        AftershockTriggerCount++;
    }

    private void ShowAttackVisual(Node3D activeVisual)
    {
        _slashVisual.Visible = activeVisual == _slashVisual;
        _pierceVisual.Visible = activeVisual == _pierceVisual;
        _aftershockVisual.Visible = activeVisual == _aftershockVisual;
        _attackVisual.Visible = true;
    }

    private void UpdateMutationParts()
    {
        SetMutationPartVisible("WhirlingBlade", SelectedMutation == MutationId.WhirlingBlade);
        SetMutationPartVisible("Aftershock", SelectedMutation == MutationId.Aftershock);
        SetMutationPartVisible("PiercingThrust", SelectedMutation == MutationId.Piercing);
        if (_visualRoot.FindChild("CeramicBlade", true, false) is Node3D baseBlade)
        {
            baseBlade.Visible = SelectedMutation != MutationId.Piercing;
        }
    }

    private void SetMutationPartVisible(string partName, bool visible)
    {
        var part = _visualRoot.GetNodeOrNull<Node3D>($"MutationParts/{partName}");
        if (part is not null)
        {
            part.Visible = visible;
        }
    }

    private void FaceVisual(Vector3 direction)
    {
        direction.Y = 0.0f;
        if (direction.LengthSquared() <= 0.0001f)
        {
            return;
        }

        _visualRoot.LookAt(_visualRoot.GlobalPosition + direction.Normalized(), Vector3.Up);
    }

    private void OnHitConfirmed(string tag, Vector3 position)
    {
        _presentation.PlayHitConfirm();
    }

    private void UpdateDebugHud()
    {
        _deviceLabel.Text = $"Input · {FormatDevice(_deviceManager.ActiveDevice)}";
        _aimLabel.Text = $"Aim · {_lastAimDirection.X:0.00}, {_lastAimDirection.Z:0.00}";
    }

    private static string FormatDevice(InputDeviceManager.DeviceKind device)
    {
        return device switch
        {
            InputDeviceManager.DeviceKind.PlayStation => "PlayStation",
            InputDeviceManager.DeviceKind.Xbox => "Xbox",
            _ => "Keyboard + Mouse",
        };
    }
}
