using System;
using System.Collections.Generic;
using Godot;

namespace ShiftingArena.Run;

public enum RunPhase
{
    Boot,
    Title,
    ActI,
    Mutation1,
    TransitionII,
    MutationPractice,
    MiniBoss,
    Victory,
    Defeat,
    Results,
    Failed,
}

[Flags]
public enum PauseReason
{
    None = 0,
    Manual = 1 << 0,
    FocusLost = 1 << 1,
    Mutation = 1 << 2,
    HitStop = 1 << 3,
}

public enum RunFailureCode
{
    None,
    MissingNode,
    MissingInputAction,
    MissingResource,
    NavigationTimeout,
    UnexpectedState,
}

[Flags]
internal enum PendingRunRequest
{
    None = 0,
    Start = 1 << 0,
    ActCleared = 1 << 1,
    MutationSelected = 1 << 2,
    TransitionCompleted = 1 << 3,
    PracticeCleared = 1 << 4,
    BossDefeated = 1 << 5,
    PlayerDefeated = 1 << 6,
    PauseToggle = 1 << 7,
    FocusLost = 1 << 8,
    FocusGained = 1 << 9,
    ShowResults = 1 << 10,
    Restart = 1 << 11,
    Abandon = 1 << 12,
    HitStopRequested = 1 << 13,
}

public partial class RunController : Node
{
    private const int NavigationCheckDeadlineFrames = 120;
    internal const ulong TerminalHoldPhysicsFrames = 30;

    private static int _reloadSmokeGeneration;

    private readonly Dictionary<PendingRunRequest, ulong> _pending = new();
    private readonly string[] _defaultRequiredActions =
    [
        "move_left",
        "move_right",
        "move_up",
        "move_down",
        "aim_left",
        "aim_right",
        "aim_up",
        "aim_down",
        "primary_attack",
        "roll",
        "interact",
        "pause",
    ];

    private readonly NodePath[] _defaultRequiredNodes =
    [
        new("Player"),
        new("Player/Health"),
        new("Player/Hurtbox"),
        new("Player/AttackHitbox"),
        new("CameraRig"),
        new("PresentationDirector"),
        new("EncounterController"),
        new("EnemyContainer"),
        new("EnemySpawns/SpawnA"),
        new("EnemySpawns/SpawnB"),
        new("EnemySpawns/SpawnC"),
        new("RecoveryPoint"),
        new("PhaseGeometry"),
        new("BossFloorGlow"),
        new("HUD"),
        new("HUD/RunHUD/Phase"),
        new("HUD/RunHUD/Objective"),
        new("HUD/ContextHUD/Mutation"),
        new("HUD/ContextHUD/Device"),
        new("HUD/BossHUD"),
        new("HUD/TitleOverlay"),
        new("HUD/PauseOverlay"),
        new("HUD/ResultsOverlay"),
        new("HUD/FailureOverlay"),
        new("HUD/MutationOverlay"),
        new("HUD/TransitionOverlay"),
        new("HUD/ScreenFlash"),
    ];

    private readonly string[] _defaultRequiredResources =
    [
        "res://scenes/Main.tscn",
        "res://scenes/enemies/ChaserEnemy.tscn",
        "res://scenes/enemies/ShooterEnemy.tscn",
        "res://scenes/enemies/MiniBoss.tscn",
        "res://resources/mutations/whirling_blade.tres",
        "res://resources/mutations/aftershock.tres",
        "res://resources/mutations/piercing_thrust.tres",
    ];

    private Label? _phaseLabel;
    private Label? _clockLabel;
    private Label? _failureLabel;
    private Label? _resultLabel;
    private CanvasItem? _titleOverlay;
    private CanvasItem? _pauseOverlay;
    private CanvasItem? _resultsOverlay;
    private CanvasItem? _failureOverlay;
    private bool _reloadCommitted;
    private Node3D? _navBossSpawn;
    private Node3D? _navSafePad;
    private bool _navigationCheckActive;
    private int _navigationCheckFrames;
    private double _hitStopDeadline;
    private double _pendingHitStopDurationSeconds;

    [Export] public bool ValidateOnReady { get; set; } = true;
    [Export] public bool LogFailures { get; set; } = true;
    [Export] public Godot.Collections.Array<NodePath> RequiredNodePaths { get; set; } = [];
    [Export] public Godot.Collections.Array<string> RequiredInputActions { get; set; } = [];
    [Export] public Godot.Collections.Array<string> RequiredResourcePaths { get; set; } = [];

    /// <summary>
    /// Unscaled monotonic time source for hit-stop deadlines. Swappable in
    /// tests so expiry is deterministic instead of depending on real
    /// wall-clock or physics-frame timing.
    /// </summary>
    internal Func<double> MonotonicSecondsProvider { get; set; } = () => Time.GetTicksUsec() / 1_000_000.0;

    public RunPhase CurrentPhase { get; private set; } = RunPhase.Boot;
    public PauseReason ActivePauseReasons { get; private set; }
    public RunFailureCode CurrentFailure { get; private set; } = RunFailureCode.None;
    public double RunClockSeconds { get; private set; }
    public int TransitionCount { get; private set; }

    public bool IsGameplayActive =>
        CurrentPhase is RunPhase.ActI or RunPhase.MutationPractice or RunPhase.MiniBoss;

    public override void _EnterTree()
    {
        ProcessMode = ProcessModeEnum.Always;
    }

    public override void _Ready()
    {
        CacheUi();

        if (ValidateOnReady && !ValidateDependencies())
        {
            return;
        }

        CommitPhase(RunPhase.Title);
        HandleReloadSmoke();
    }

    public override void _PhysicsProcess(double delta)
    {
        if (ActivePauseReasons.HasFlag(PauseReason.HitStop) &&
            MonotonicSecondsProvider() >= _hitStopDeadline)
        {
            SetPauseReason(PauseReason.HitStop, false);
        }

        var frame = Engine.GetPhysicsFrames();
        var eligible = TakeEligibleRequests(frame);
        if (eligible != PendingRunRequest.None)
        {
            ResolveRequests(eligible, frame);
        }

        if (_navigationCheckActive)
        {
            TickArenaNavigationCheck();
        }

        if (IsClockRunning())
        {
            RunClockSeconds += delta;
            if (_clockLabel is not null)
            {
                _clockLabel.Text = FormatClock(RunClockSeconds);
            }
        }
    }

    public override void _UnhandledInput(InputEvent inputEvent)
    {
        if (inputEvent.IsActionPressed("pause"))
        {
            if (CurrentPhase != RunPhase.Mutation1)
            {
                RequestPauseToggle();
                GetViewport().SetInputAsHandled();
            }
            return;
        }

        if (!inputEvent.IsActionPressed("interact") &&
            !inputEvent.IsActionPressed("primary_attack"))
        {
            return;
        }

        if (CurrentPhase == RunPhase.Title)
        {
            RequestStart();
            GetViewport().SetInputAsHandled();
        }
        else if (CurrentPhase is RunPhase.Results or RunPhase.Failed)
        {
            RequestRestart();
            GetViewport().SetInputAsHandled();
        }
    }

    public override void _Notification(int what)
    {
        if (what == NotificationApplicationFocusOut)
        {
            RequestFocusChanged(true);
        }
        else if (what == NotificationApplicationFocusIn)
        {
            RequestFocusChanged(false);
        }
    }

    public override void _ExitTree()
    {
        _hitStopDeadline = 0.0;
        _pendingHitStopDurationSeconds = 0.0;
        if (GetTree() is { } tree)
        {
            tree.Paused = false;
        }
    }

    public void RequestStart() => QueueRequest(PendingRunRequest.Start);
    public void RequestActCleared() => QueueRequest(PendingRunRequest.ActCleared);
    public void RequestMutationSelected() => QueueRequest(PendingRunRequest.MutationSelected);
    public void RequestTransitionCompleted() => QueueRequest(PendingRunRequest.TransitionCompleted);
    public void RequestPracticeCleared() => QueueRequest(PendingRunRequest.PracticeCleared);
    public void RequestBossDefeated() => QueueRequest(PendingRunRequest.BossDefeated);
    public void RequestPlayerDefeated() => QueueRequest(PendingRunRequest.PlayerDefeated);
    public void RequestPauseToggle() => QueueRequest(PendingRunRequest.PauseToggle);
    public void RequestRestart() => QueueRequest(PendingRunRequest.Restart);
    public void RequestAbandon() => QueueRequest(PendingRunRequest.Abandon);

    /// <summary>
    /// Queues a hit-stop pause so it takes effect after the current physics
    /// tick's combat processing finishes, not mid-tick. Overlapping requests
    /// extend the deadline; they never shorten it or stack additively.
    /// </summary>
    public void RequestHitStop(double durationSeconds)
    {
        if (durationSeconds <= 0.0)
        {
            return;
        }

        _pendingHitStopDurationSeconds = Math.Max(_pendingHitStopDurationSeconds, durationSeconds);
        QueueRequest(PendingRunRequest.HitStopRequested);
    }

    public void RequestFocusChanged(bool focusLost)
    {
        QueueRequest(focusLost ? PendingRunRequest.FocusLost : PendingRunRequest.FocusGained);
    }

    public void SetPauseReason(PauseReason reason, bool enabled)
    {
        ActivePauseReasons = enabled
            ? ActivePauseReasons | reason
            : ActivePauseReasons & ~reason;
        ApplyPauseState();
    }

    public void ReportFailure(RunFailureCode code, string technicalContext)
    {
        if (code == RunFailureCode.None || CurrentPhase == RunPhase.Failed)
        {
            return;
        }

        if (LogFailures)
        {
            GD.PushError($"RUN_FAILURE code={code} phase={CurrentPhase} context={technicalContext}");
        }
        CurrentFailure = code;
        _pending.Clear();
        ActivePauseReasons = PauseReason.None;
        _hitStopDeadline = 0.0;
        _pendingHitStopDurationSeconds = 0.0;
        CurrentPhase = RunPhase.Failed;
        TransitionCount++;
        ApplyPauseState();
        RefreshUi();
    }

    public static string GetSafeFailureMessage(RunFailureCode code)
    {
        return code switch
        {
            RunFailureCode.MissingNode => "The demo could not start (E01). Restart to try again.",
            RunFailureCode.MissingInputAction => "Controls could not be loaded (E02). Restart to try again.",
            RunFailureCode.MissingResource => "Required game data is unavailable (E03). Restart to try again.",
            RunFailureCode.NavigationTimeout => "The arena could not become ready (E04). Restart to try again.",
            RunFailureCode.UnexpectedState => "The run stopped safely (E05). Restart to try again.",
            _ => string.Empty,
        };
    }

    internal static RunPhase DecideNextPhase(RunPhase phase, PendingRunRequest requests)
    {
        if (phase == RunPhase.MiniBoss &&
            requests.HasFlag(PendingRunRequest.BossDefeated))
        {
            return RunPhase.Victory;
        }

        if (phase is RunPhase.ActI or RunPhase.MutationPractice or RunPhase.MiniBoss &&
            requests.HasFlag(PendingRunRequest.PlayerDefeated))
        {
            return RunPhase.Defeat;
        }

        return phase switch
        {
            RunPhase.Title when requests.HasFlag(PendingRunRequest.Start) => RunPhase.ActI,
            RunPhase.ActI when requests.HasFlag(PendingRunRequest.ActCleared) => RunPhase.Mutation1,
            RunPhase.Mutation1 when requests.HasFlag(PendingRunRequest.MutationSelected) => RunPhase.TransitionII,
            RunPhase.TransitionII when requests.HasFlag(PendingRunRequest.TransitionCompleted) => RunPhase.MutationPractice,
            RunPhase.MutationPractice when requests.HasFlag(PendingRunRequest.PracticeCleared) => RunPhase.MiniBoss,
            RunPhase.Victory or RunPhase.Defeat when requests.HasFlag(PendingRunRequest.ShowResults) => RunPhase.Results,
            _ => phase,
        };
    }

    internal void ResolvePendingForFrame(ulong frame)
    {
        var eligible = TakeEligibleRequests(frame);
        if (eligible != PendingRunRequest.None)
        {
            ResolveRequests(eligible, frame);
        }
    }

    private bool ValidateDependencies()
    {
        var root = GetParent();
        var nodePaths = RequiredNodePaths.Count > 0
            ? RequiredNodePaths
            : new Godot.Collections.Array<NodePath>(_defaultRequiredNodes);
        foreach (var path in nodePaths)
        {
            if (root.GetNodeOrNull(path) is null)
            {
                ReportFailure(RunFailureCode.MissingNode, $"missing_node={path}");
                return false;
            }
        }

        var actions = RequiredInputActions.Count > 0
            ? RequiredInputActions
            : new Godot.Collections.Array<string>(_defaultRequiredActions);
        foreach (var action in actions)
        {
            if (!InputMap.HasAction(action))
            {
                ReportFailure(RunFailureCode.MissingInputAction, $"missing_action={action}");
                return false;
            }
        }

        var resources = RequiredResourcePaths.Count > 0
            ? RequiredResourcePaths
            : new Godot.Collections.Array<string>(_defaultRequiredResources);
        foreach (var resourcePath in resources)
        {
            if (!ResourceLoader.Exists(resourcePath))
            {
                ReportFailure(RunFailureCode.MissingResource, $"missing_resource={resourcePath}");
                return false;
            }
        }

        return true;
    }

    private void QueueRequest(PendingRunRequest request)
    {
        if (CurrentPhase == RunPhase.Failed && request != PendingRunRequest.Restart)
        {
            return;
        }

        if (!_pending.ContainsKey(request))
        {
            _pending.Add(request, Engine.GetPhysicsFrames());
        }
    }

    private PendingRunRequest TakeEligibleRequests(ulong currentFrame)
    {
        var eligible = PendingRunRequest.None;
        var consumed = new List<PendingRunRequest>();
        foreach (var pair in _pending)
        {
            if (pair.Value < currentFrame)
            {
                eligible |= pair.Key;
                consumed.Add(pair.Key);
            }
        }

        foreach (var request in consumed)
        {
            _pending.Remove(request);
        }

        return eligible;
    }

    private void ResolveRequests(PendingRunRequest requests, ulong frame)
    {
        if (requests.HasFlag(PendingRunRequest.Restart) &&
            CurrentPhase is RunPhase.Results or RunPhase.Failed)
        {
            ReloadRunScene();
            return;
        }

        if (requests.HasFlag(PendingRunRequest.Abandon) && CurrentPhase == RunPhase.Mutation1)
        {
            ReloadRunScene();
            return;
        }

        var nextPhase = DecideNextPhase(CurrentPhase, requests);
        if (nextPhase != CurrentPhase)
        {
            CommitPhase(nextPhase);
            if (nextPhase is RunPhase.Victory or RunPhase.Defeat)
            {
                _pending.Clear();
                QueueRequestAt(PendingRunRequest.ShowResults, frame + TerminalHoldPhysicsFrames);
            }
            return;
        }

        if (!CanPause(CurrentPhase))
        {
            return;
        }

        if (requests.HasFlag(PendingRunRequest.FocusLost))
        {
            SetPauseReason(PauseReason.FocusLost, true);
        }
        if (requests.HasFlag(PendingRunRequest.FocusGained))
        {
            SetPauseReason(PauseReason.FocusLost, false);
        }
        if (requests.HasFlag(PendingRunRequest.PauseToggle) &&
            CurrentPhase != RunPhase.Mutation1)
        {
            SetPauseReason(
                PauseReason.Manual,
                !ActivePauseReasons.HasFlag(PauseReason.Manual));
        }
        if (requests.HasFlag(PendingRunRequest.HitStopRequested))
        {
            var newDeadline = MonotonicSecondsProvider() + _pendingHitStopDurationSeconds;
            _hitStopDeadline = Math.Max(_hitStopDeadline, newDeadline);
            _pendingHitStopDurationSeconds = 0.0;
            SetPauseReason(PauseReason.HitStop, true);
        }
    }

    private void CommitPhase(RunPhase nextPhase)
    {
        CurrentPhase = nextPhase;
        TransitionCount++;

        if (nextPhase == RunPhase.Mutation1)
        {
            SetPauseReason(PauseReason.Mutation, true);
        }
        else if (nextPhase == RunPhase.TransitionII)
        {
            SetPauseReason(PauseReason.Mutation, false);
            BeginArenaTransition();
        }
        else if (nextPhase is RunPhase.Victory or RunPhase.Defeat or RunPhase.Results)
        {
            _pending.Clear();
            ActivePauseReasons = PauseReason.None;
            _hitStopDeadline = 0.0;
            _pendingHitStopDurationSeconds = 0.0;
            ApplyPauseState();
        }

        RefreshUi();
    }

    private void ReloadRunScene()
    {
        if (_reloadCommitted)
        {
            return;
        }

        _reloadCommitted = true;
        _pending.Clear();
        ActivePauseReasons = PauseReason.None;
        _hitStopDeadline = 0.0;
        _pendingHitStopDurationSeconds = 0.0;
        GetTree().Paused = false;
        CallDeferred(MethodName.ReloadCurrentScene);
    }

    private void ReloadCurrentScene()
    {
        var error = GetTree().ReloadCurrentScene();
        if (error != Error.Ok)
        {
            _reloadCommitted = false;
            ReportFailure(RunFailureCode.UnexpectedState, $"reload_error={error}");
        }
    }

    private void QueueRequestAt(PendingRunRequest request, ulong frame)
    {
        _pending[request] = frame;
    }

    private void BeginArenaTransition()
    {
        var root = GetParent();
        var phaseI = root.GetNodeOrNull<NavigationRegion3D>("PhaseI");
        var phaseBoss = root.GetNodeOrNull<NavigationRegion3D>("PhaseBoss");
        var pillars = root.GetNodeOrNull<Node3D>("PhaseGeometry/BossPillars");
        var safePad = root.GetNodeOrNull<Node3D>("SafePad");
        var player = root.GetNodeOrNull<Node3D>("Player");
        var bossSpawn = root.GetNodeOrNull<Node3D>("EnemySpawns/SpawnA");

        if (phaseI is null || phaseBoss is null || safePad is null || player is null || bossSpawn is null)
        {
            ReportFailure(RunFailureCode.MissingNode, "arena_transition_missing_node");
            return;
        }

        player.GlobalPosition = new Vector3(
            safePad.GlobalPosition.X,
            player.GlobalPosition.Y,
            safePad.GlobalPosition.Z);
        phaseI.Enabled = false;
        phaseBoss.Enabled = true;
        if (pillars is not null)
        {
            SetPillarsActive(pillars, true);
        }

        _navSafePad = safePad;
        _navBossSpawn = bossSpawn;
        _navigationCheckActive = true;
        _navigationCheckFrames = 0;
    }

    private void TickArenaNavigationCheck()
    {
        if (CurrentPhase != RunPhase.TransitionII)
        {
            _navigationCheckActive = false;
            return;
        }

        _navigationCheckFrames++;
        if (_navigationCheckFrames <= 1)
        {
            return;
        }

        if (_navBossSpawn is null || _navSafePad is null)
        {
            _navigationCheckActive = false;
            ReportFailure(RunFailureCode.NavigationTimeout, "arena_transition_missing_probe_points");
            return;
        }

        var map = GetTree().Root.World3D.NavigationMap;
        var path = NavigationServer3D.MapGetPath(map, _navBossSpawn.GlobalPosition, _navSafePad.GlobalPosition, true);
        if (path.Length >= 2)
        {
            var startError = PlanarDistance(path[0], _navBossSpawn.GlobalPosition);
            var endError = PlanarDistance(path[^1], _navSafePad.GlobalPosition);
            if (startError <= 0.25f && endError <= 0.25f)
            {
                _navigationCheckActive = false;
                RequestTransitionCompleted();
                return;
            }
        }

        if (_navigationCheckFrames >= NavigationCheckDeadlineFrames)
        {
            _navigationCheckActive = false;
            ReportFailure(RunFailureCode.NavigationTimeout, "arena_transition_navigation_timeout");
        }
    }

    private static float PlanarDistance(Vector3 a, Vector3 b)
    {
        return new Vector2(a.X - b.X, a.Z - b.Z).Length();
    }

    private static void SetPillarsActive(Node3D pillars, bool active)
    {
        pillars.Visible = active;
        foreach (var child in pillars.GetChildren())
        {
            if (child is not StaticBody3D body)
            {
                continue;
            }

            foreach (var grandchild in body.GetChildren())
            {
                if (grandchild is CollisionShape3D shape)
                {
                    shape.Disabled = !active;
                }
            }
        }
    }

    private void ApplyPauseState()
    {
        GetTree().Paused =
            ActivePauseReasons != PauseReason.None ||
            CurrentPhase == RunPhase.Failed;
        if (_pauseOverlay is not null)
        {
            _pauseOverlay.Visible =
                ActivePauseReasons.HasFlag(PauseReason.Manual) ||
                ActivePauseReasons.HasFlag(PauseReason.FocusLost);
        }
    }

    private bool IsClockRunning()
    {
        return ActivePauseReasons == PauseReason.None &&
            CurrentPhase is RunPhase.ActI or RunPhase.TransitionII or
                RunPhase.MutationPractice or RunPhase.MiniBoss;
    }

    private static bool CanPause(RunPhase phase)
    {
        return phase is RunPhase.ActI or RunPhase.Mutation1 or
            RunPhase.MutationPractice or RunPhase.MiniBoss;
    }

    private void CacheUi()
    {
        _phaseLabel = GetNodeOrNull<Label>("../HUD/RunHUD/Phase");
        _clockLabel = GetNodeOrNull<Label>("../HUD/RunHUD/Clock");
        _failureLabel = GetNodeOrNull<Label>("../HUD/FailureOverlay/Message");
        _resultLabel = GetNodeOrNull<Label>("../HUD/ResultsOverlay/Result");
        _titleOverlay = GetNodeOrNull<CanvasItem>("../HUD/TitleOverlay");
        _pauseOverlay = GetNodeOrNull<CanvasItem>("../HUD/PauseOverlay");
        _resultsOverlay = GetNodeOrNull<CanvasItem>("../HUD/ResultsOverlay");
        _failureOverlay = GetNodeOrNull<CanvasItem>("../HUD/FailureOverlay");

        var startButton = GetNodeOrNull<Button>("../HUD/TitleOverlay/Start");
        if (startButton is not null)
        {
            startButton.Pressed += RequestStart;
        }
        var resultRestart = GetNodeOrNull<Button>("../HUD/ResultsOverlay/Restart");
        if (resultRestart is not null)
        {
            resultRestart.Pressed += RequestRestart;
        }
        var failureRestart = GetNodeOrNull<Button>("../HUD/FailureOverlay/Restart");
        if (failureRestart is not null)
        {
            failureRestart.Pressed += RequestRestart;
        }
    }

    private void RefreshUi()
    {
        if (_phaseLabel is not null)
        {
            _phaseLabel.Text = CurrentPhase switch
            {
                RunPhase.ActI => "ACT I · SURVIVE",
                RunPhase.Mutation1 => "MUTATION · CHOOSE",
                RunPhase.TransitionII => "ARENA · SHIFTING",
                RunPhase.MutationPractice => "PRACTICE · ADAPT",
                RunPhase.MiniBoss => "MINI BOSS · FINISH IT",
                _ => CurrentPhase.ToString().ToUpperInvariant(),
            };
        }

        if (_titleOverlay is not null)
        {
            _titleOverlay.Visible = CurrentPhase == RunPhase.Title;
        }
        if (_resultsOverlay is not null)
        {
            _resultsOverlay.Visible = CurrentPhase == RunPhase.Results;
        }
        if (_failureOverlay is not null)
        {
            _failureOverlay.Visible = CurrentPhase == RunPhase.Failed;
        }
        if (_failureLabel is not null)
        {
            _failureLabel.Text = GetSafeFailureMessage(CurrentFailure);
        }
        if (_resultLabel is not null)
        {
            _resultLabel.Text = CurrentPhase == RunPhase.Results
                ? "RUN COMPLETE"
                : string.Empty;
        }
    }

    private void HandleReloadSmoke()
    {
        if (!Array.Exists(OS.GetCmdlineUserArgs(), value => value == "--t2-reload-smoke"))
        {
            return;
        }

        if (_reloadSmokeGeneration == 0)
        {
            _reloadSmokeGeneration = 1;
            CommitPhase(RunPhase.Results);
            RequestRestart();
            return;
        }

        _reloadSmokeGeneration = 0;
        GD.Print("T2_RELOAD_PASS");
        GetTree().Quit(0);
    }

    private static string FormatClock(double seconds)
    {
        var totalSeconds = Math.Max(0, (int)seconds);
        return $"{totalSeconds / 60:00}:{totalSeconds % 60:00}";
    }
}
