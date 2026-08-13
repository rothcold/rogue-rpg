using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using ShiftingArena.Actors.Player;
using ShiftingArena.Combat;
using ShiftingArena.Encounters;
using ShiftingArena.Enemies;
using ShiftingArena.Presentation;
using ShiftingArena.Run;
using ShiftingArena.Ui;

namespace ShiftingArena.Tests.Integration;

public partial class T8PerformanceSmoke : Node
{
    private const double DefaultDurationSeconds = 60.0;
    private const double CpuBudgetMilliseconds = 12.0;
    private const double GpuBudgetMilliseconds = 12.0;
    private const double TransitionFrameBudgetMilliseconds = 33.3;

    /// <summary>
    /// Bounded synthetic query fixture size. Matches
    /// <see cref="Hitbox3D.MaximumQueryResults"/> so the worst case the
    /// resolver can return is actually measured.
    /// </summary>
    private const int SyntheticHurtboxCount = 32;

    /// <summary>Queries issued per blade sweep sample (base, middle, tip).</summary>
    private const int QueriesPerSweepSample = 3;

    private readonly List<double> _combatCpuMilliseconds = [];
    private readonly List<double> _combatGpuMilliseconds = [];
    private readonly List<double> _combatGpuSynchronizedUpperBoundMilliseconds = [];
    private readonly List<double> _combatWallMilliseconds = [];
    private readonly List<double> _transitionWallMilliseconds = [];
    private readonly List<double> _combatDrawCalls = [];
    private readonly List<double> _combatPrimitives = [];
    private readonly HashSet<MutationId> _coveredMutations = [];
    private readonly Dictionary<RunPhase, string> _phaseScreenshots = [];
    private readonly Dictionary<RunPhase, int> _phaseScreenshotFrames = [];

    private bool _firstWaveKilled;
    private bool _secondWaveKilled;
    private bool _mutationSelected;
    private bool _practiceKilled;
    private bool _bossKilled;
    private bool _sawActI;
    private bool _sawTransition;
    private bool _sawPractice;
    private bool _sawBoss;
    private double _durationSeconds;
    private double _transitionSamplingUntilSeconds = -1.0;
    private ulong _previousFrameUsec;
    private string _screenshotDirectory = string.Empty;

    private PlayerController _player = null!;
    private Hitbox3D _playerHitbox = null!;
    private PresentationDirector _presentation = null!;
    private readonly List<(Node3D Target, HealthComponent Health)> _controlledTargets = [];
    private BoneAttachment3D _weaponBaseSocket = null!;
    private BoneAttachment3D _weaponTipSocket = null!;
    private Vector3 _recordedMidBladeOffset;
    private Vector3 _recordedTipOffset;
    private float _recordedBestReach;
    private int _attacksRequested;
    private bool _syntheticFixtureRan;
    private int _syntheticFixtureQueries;
    private int _syntheticFixtureColliders;
    private double _syntheticFixtureMaxMilliseconds;

    public override async void _Ready()
    {
        var args = OS.GetCmdlineUserArgs();
        if (!Array.Exists(args, value => value == "--t8-performance-smoke"))
        {
            return;
        }

        ProcessMode = ProcessModeEnum.Always;
        try
        {
            await RunPerformanceRoute(ParseDuration(args));
        }
        catch (Exception exception)
        {
            GetTree().Paused = false;
            GD.PushError($"T8_PERFORMANCE_FAIL: {exception.Message}");
            GetTree().Quit(1);
        }
    }

    private async Task RunPerformanceRoute(double durationSeconds)
    {
        Require(DisplayServer.GetName() != "headless", "Performance smoke must run in a visible display server.");
        _durationSeconds = durationSeconds;

        DisplayServer.WindowSetSize(new Vector2I(1920, 1080));
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        Engine.MaxFps = 0;
        RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(), true);
        _screenshotDirectory = ProjectSettings.GlobalizePath("user://t8-performance-smoke");
        var directoryError = DirAccess.MakeDirRecursiveAbsolute(_screenshotDirectory);
        Require(directoryError == Error.Ok || directoryError == Error.AlreadyExists,
            $"Could not create performance screenshot directory: {directoryError}.");

        var controller = GetNode<RunController>("../RunController");
        var encounter = GetNode<EncounterController>("../EncounterController");
        var enemies = GetNode<Node3D>("../EnemyContainer");
        GetNode<Hurtbox3D>("../Player/Hurtbox").IsInvulnerable = true;

        _player = GetNode<PlayerController>("../Player");
        _playerHitbox = _player.GetNode<Hitbox3D>("AttackHitbox");
        _presentation = GetNode<PresentationDirector>("../PresentationDirector");
        _weaponBaseSocket = GetNode<BoneAttachment3D>("../Player/VisualRoot/WeaponBaseSocket");
        _weaponTipSocket = GetNode<BoneAttachment3D>("../Player/VisualRoot/WeaponTipSocket");

        // Hit-stop is functionally covered by the unit suite. Here it must be
        // off: a route that spends measured frames paused would report a
        // flattering frame time it never actually achieved under load.
        _presentation.HitStopSeconds = 0.0f;
        CreateControlledTargets();

        controller.RequestStart();
        var startedUsec = Time.GetTicksUsec();
        _previousFrameUsec = startedUsec;

        while (ElapsedSeconds(startedUsec) < durationSeconds)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            // Automated visible runs may lose host-window focus when launched
            // by CI or an agent. Focus pause is a player-facing behavior, not a
            // performance condition, so keep the fixed route advancing.
            if (controller.ActivePauseReasons.HasFlag(PauseReason.FocusLost))
            {
                controller.SetPauseReason(PauseReason.FocusLost, false);
            }
            if (controller.ActivePauseReasons.HasFlag(PauseReason.HitStop))
            {
                controller.SetPauseReason(PauseReason.HitStop, false);
            }
            var elapsed = ElapsedSeconds(startedUsec);
            RecordBladeGeometry();
            SampleFrame(controller.CurrentPhase, elapsed);
            DriveRoute(controller, encounter, enemies, elapsed);
            DriveMeleeAttacks(controller);
        }

        await RunSyntheticQueryFixture();
        ValidateAndReport(durationSeconds);
        GetTree().Quit(0);
    }

    private void DriveRoute(
        RunController controller,
        EncounterController encounter,
        Node3D enemies,
        double elapsedSeconds)
    {
        switch (controller.CurrentPhase)
        {
            case RunPhase.ActI:
                _sawActI = true;
                CapturePhaseScreenshot(RunPhase.ActI, "ActI");
                if (!_firstWaveKilled &&
                    elapsedSeconds >= _durationSeconds * 0.20 &&
                    encounter.LivingEnemyCount > 0)
                {
                    KillLivingEnemies(enemies);
                    _firstWaveKilled = true;
                }
                else if (_firstWaveKilled &&
                    !_secondWaveKilled &&
                    elapsedSeconds >= _durationSeconds * (22.0 / 60.0) &&
                    encounter.LivingEnemyCount > 0)
                {
                    KillLivingEnemies(enemies);
                    _secondWaveKilled = true;
                }
                break;
            case RunPhase.Mutation1 when !_mutationSelected:
                GetNode<MutationSelectUI>("../HUD/MutationOverlay").ConfirmSelection(0);
                _coveredMutations.Add(MutationId.WhirlingBlade);
                _mutationSelected = true;
                break;
            case RunPhase.TransitionII:
                _sawTransition = true;
                CapturePhaseScreenshot(RunPhase.TransitionII, "TransitionII");
                break;
            case RunPhase.MutationPractice:
                _sawPractice = true;
                CapturePhaseScreenshot(RunPhase.MutationPractice, "MutationPractice");
                var player = GetNode<PlayerController>("../Player");
                if (elapsedSeconds >= _durationSeconds * 0.50 &&
                    !_coveredMutations.Contains(MutationId.Aftershock))
                {
                    player.SetMutation(MutationId.Aftershock);
                    _coveredMutations.Add(MutationId.Aftershock);
                }
                if (elapsedSeconds >= _durationSeconds * 0.54 &&
                    !_coveredMutations.Contains(MutationId.Piercing))
                {
                    player.SetMutation(MutationId.Piercing);
                    _coveredMutations.Add(MutationId.Piercing);
                }
                if (!_practiceKilled &&
                    elapsedSeconds >= _durationSeconds * 0.58 &&
                    encounter.LivingEnemyCount > 0)
                {
                    KillLivingEnemies(enemies);
                    _practiceKilled = true;
                }
                break;
            case RunPhase.MiniBoss:
                _sawBoss = true;
                CapturePhaseScreenshot(RunPhase.MiniBoss, "MiniBoss");
                if (!_bossKilled &&
                    elapsedSeconds >= _durationSeconds * 0.90 &&
                    encounter.LivingEnemyCount > 0)
                {
                    KillLivingEnemies(enemies);
                    _bossKilled = true;
                }
                break;
        }
    }

    /// <summary>
    /// Two high-health targets parked inside the player's blade path. They
    /// never die, so every attack in the route resolves real collision work
    /// against real hurtboxes instead of sweeping empty space.
    /// </summary>
    private void CreateControlledTargets()
    {
        for (var index = 0; index < 2; index++)
        {
            var target = new Node3D();
            var health = new HealthComponent { Name = "Health", MaxHealth = 1_000_000.0f };
            var hurtbox = new Hurtbox3D
            {
                Name = "Hurtbox",
                Faction = Faction.Enemy,
                Monitoring = false,
                CollisionLayer = 64,
                CollisionMask = 0,
            };
            hurtbox.AddChild(new CollisionShape3D { Shape = new SphereShape3D { Radius = 0.7f } });
            target.AddChild(health);
            target.AddChild(hurtbox);
            GetNode<Node3D>("../EnemyContainer").AddChild(target);
            target.GlobalPosition = _player.GlobalPosition + (Vector3.Right * (1.4f + index));
            _controlledTargets.Add((target, health));
        }
    }

    /// <summary>
    /// Learns where the primary blade actually travels by keeping the
    /// farthest-reaching sample seen during any armed damage window. The
    /// controlled targets are then parked on that observed path instead of a
    /// guessed offset.
    /// </summary>
    private void RecordBladeGeometry()
    {
        // Calibration only. ForceUpdateTransform on the skeleton sockets is
        // harness cost, not game cost, and this loop runs at uncapped render
        // rate; leaving it on for the whole route would inflate the very CPU
        // number the gate is measuring. A few attacks pin the geometry.
        if (_attacksRequested > 4 || !_playerHitbox.IsActive)
        {
            return;
        }

        _weaponBaseSocket.ForceUpdateTransform();
        _weaponTipSocket.ForceUpdateTransform();
        var origin = _player.GlobalPosition;
        var tipOffset = _weaponTipSocket.GlobalPosition - origin;
        var planar = new Vector3(tipOffset.X, 0.0f, tipOffset.Z).Length();
        if (planar <= _recordedBestReach)
        {
            return;
        }

        _recordedBestReach = planar;
        _recordedTipOffset = tipOffset;
        _recordedMidBladeOffset =
            ((_weaponBaseSocket.GlobalPosition + _weaponTipSocket.GlobalPosition) * 0.5f) - origin;
    }

    /// <summary>
    /// Cycles the three converted mutations so all four attack kinds
    /// (base, Piercing, Whirling first, Whirling second) run under load.
    /// </summary>
    private void DriveMeleeAttacks(RunController controller)
    {
        if (controller.CurrentPhase is not (RunPhase.ActI or RunPhase.MiniBoss) ||
            _player.State != PlayerController.PlayerState.Move)
        {
            return;
        }

        var mutation = (_attacksRequested % 3) switch
        {
            0 => MutationId.None,
            1 => MutationId.Piercing,
            _ => MutationId.WhirlingBlade,
        };
        if (_player.SelectedMutation != mutation)
        {
            _player.SetMutation(mutation);
        }

        // Re-anchor to the player's live position using the blade offsets
        // observed on previous swings. The arena transition teleports the
        // player to the safe pad, and the authored arc does not run straight
        // down the attack axis, so a fixed guess would sweep past the targets.
        if (_recordedBestReach > 0.0f)
        {
            var offsets = new[] { _recordedMidBladeOffset, _recordedTipOffset };
            for (var index = 0; index < _controlledTargets.Count; index++)
            {
                var target = _controlledTargets[index].Target;
                if (GodotObject.IsInstanceValid(target))
                {
                    target.GlobalPosition = _player.GlobalPosition + offsets[index];
                }
            }
        }

        if (_player.BeginAttackForDirection(Vector3.Right))
        {
            _attacksRequested++;
        }
    }

    /// <summary>
    /// Bounded worst-case query fixture: 32 synthetic hurtboxes packed inside
    /// one capsule, swept repeatedly. This is a collision-cost probe only, so
    /// it runs off to the side of the arena and never touches gameplay.
    /// </summary>
    private async Task RunSyntheticQueryFixture()
    {
        var origin = _player.GlobalPosition + (Vector3.Up * 200.0f);
        var host = new Node3D();
        GetNode<Node3D>("../EnemyContainer").AddChild(host);

        for (var index = 0; index < SyntheticHurtboxCount; index++)
        {
            var target = new Node3D();
            var health = new HealthComponent { Name = "Health", MaxHealth = 1_000_000.0f };
            var hurtbox = new Hurtbox3D
            {
                Name = "Hurtbox",
                Faction = Faction.Enemy,
                Monitoring = false,
                CollisionLayer = 64,
                CollisionMask = 0,
            };
            hurtbox.AddChild(new CollisionShape3D { Shape = new SphereShape3D { Radius = 0.2f } });
            target.AddChild(health);
            target.AddChild(hurtbox);
            host.AddChild(target);
            var angle = index / (float)SyntheticHurtboxCount * Mathf.Tau;
            target.GlobalPosition = origin + new Vector3(Mathf.Cos(angle), 0.0f, Mathf.Sin(angle)) * 0.4f;
        }

        var fixtureHitbox = new Hitbox3D { CollisionMask = 64 };
        host.AddChild(fixtureHitbox);
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);

        var damage = new DamageInfo(1.0f, Faction.Player, Vector3.Right, 0.0f, "synthetic_probe");
        for (var pass = 0; pass < 30; pass++)
        {
            // A fresh activation each pass clears deduplication, so every pass
            // pays the full accept path rather than short-circuiting.
            fixtureHitbox.ActivateSweep(damage);
            var startedUsec = Time.GetTicksUsec();
            fixtureHitbox.SweepSegment(
                origin - new Vector3(0.6f, 0.0f, 0.0f),
                origin + new Vector3(0.6f, 0.0f, 0.0f),
                origin - new Vector3(0.5f, 0.0f, 0.0f),
                origin + new Vector3(0.7f, 0.0f, 0.0f),
                radius: 0.6f);
            _syntheticFixtureMaxMilliseconds = Math.Max(
                _syntheticFixtureMaxMilliseconds,
                (Time.GetTicksUsec() - startedUsec) / 1000.0);
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }

        _syntheticFixtureQueries = fixtureHitbox.SweepQueryCount;
        _syntheticFixtureColliders = fixtureHitbox.ReturnedColliderCount;
        _syntheticFixtureRan = true;

        host.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        _previousFrameUsec = Time.GetTicksUsec();
    }

    private void SampleFrame(RunPhase phase, double elapsedSeconds)
    {
        var nowUsec = Time.GetTicksUsec();
        var wallMilliseconds = (nowUsec - _previousFrameUsec) / 1000.0;
        _previousFrameUsec = nowUsec;

        if (elapsedSeconds < 2.0)
        {
            return;
        }

        if (phase == RunPhase.TransitionII)
        {
            _transitionSamplingUntilSeconds = Math.Max(_transitionSamplingUntilSeconds, elapsedSeconds + 2.0);
        }
        if (_transitionSamplingUntilSeconds >= 0.0 && elapsedSeconds <= _transitionSamplingUntilSeconds)
        {
            _transitionWallMilliseconds.Add(wallMilliseconds);
        }

        if (phase is not (RunPhase.ActI or RunPhase.MutationPractice or RunPhase.MiniBoss))
        {
            return;
        }

        var viewportRid = GetViewport().GetViewportRid();
        var cpuMilliseconds =
            RenderingServer.GetFrameSetupTimeCpu() +
            RenderingServer.ViewportGetMeasuredRenderTimeCpu(viewportRid);
        var gpuMilliseconds = RenderingServer.ViewportGetMeasuredRenderTimeGpu(viewportRid);

        _combatWallMilliseconds.Add(wallMilliseconds);
        _combatDrawCalls.Add(RenderingServer.GetRenderingInfo(
            RenderingServer.RenderingInfo.TotalDrawCallsInFrame));
        _combatPrimitives.Add(RenderingServer.GetRenderingInfo(
            RenderingServer.RenderingInfo.TotalPrimitivesInFrame));
        if (cpuMilliseconds > 0.0)
        {
            _combatCpuMilliseconds.Add(cpuMilliseconds);
        }
        if (gpuMilliseconds > 0.0)
        {
            _combatGpuMilliseconds.Add(gpuMilliseconds);
        }

        var synchronizedDrawStartedUsec = Time.GetTicksUsec();
        RenderingServer.ForceDraw(false, 0.0);
        RenderingServer.ForceSync();
        _combatGpuSynchronizedUpperBoundMilliseconds.Add(
            (Time.GetTicksUsec() - synchronizedDrawStartedUsec) / 1000.0);
        _previousFrameUsec = Time.GetTicksUsec();
    }

    private void ValidateAndReport(double durationSeconds)
    {
        Require(_sawActI && _sawTransition && _sawPractice && _sawBoss,
            $"The fixed route did not cover all phases " +
            $"(act_i={_sawActI}, transition={_sawTransition}, " +
            $"practice={_sawPractice}, boss={_sawBoss}).");
        Require(_combatCpuMilliseconds.Count >= 120, "CPU timing returned too few valid combat samples.");
        Require(
            _combatGpuMilliseconds.Count >= 120 ||
            _combatGpuSynchronizedUpperBoundMilliseconds.Count >= 120,
            "GPU timing returned too few native or synchronized samples.");
        Require(_transitionWallMilliseconds.Count > 0, "The arena transition produced no visible-frame samples.");
        Require(_combatDrawCalls.Count >= 120 && _combatPrimitives.Count >= 120,
            "RenderingServer returned too few draw-call or primitive samples.");
        Require(_coveredMutations.SetEquals(
                [MutationId.WhirlingBlade, MutationId.Aftershock, MutationId.Piercing]),
            "The fixed route did not cycle all three mutations.");
        Require(_phaseScreenshots.Count == 4,
            "The performance route did not capture all four phase screenshots.");
        foreach (var screenshotPath in _phaseScreenshots.Values)
        {
            Require(FileAccess.FileExists(screenshotPath),
                $"Performance screenshot was not written: {screenshotPath}.");
        }

        ValidateCombatWorkOccurred();

        var cpuP95 = Percentile(_combatCpuMilliseconds, 0.95);
        var hasNativeGpuTiming = _combatGpuMilliseconds.Count >= 120;
        var gpuP95 = Percentile(
            hasNativeGpuTiming
                ? _combatGpuMilliseconds
                : _combatGpuSynchronizedUpperBoundMilliseconds,
            0.95);
        var wallP95 = Percentile(_combatWallMilliseconds, 0.95);
        var transitionMax = _transitionWallMilliseconds.Max();
        var drawCallsP95 = Percentile(_combatDrawCalls, 0.95);
        var primitivesP95 = Percentile(_combatPrimitives, 0.95);

        Require(cpuP95 < CpuBudgetMilliseconds,
            $"Combat CPU p95 was {Format(cpuP95)} ms; budget is under {Format(CpuBudgetMilliseconds)} ms.");
        Require(gpuP95 < GpuBudgetMilliseconds,
            $"Combat GPU p95 was {Format(gpuP95)} ms; budget is under {Format(GpuBudgetMilliseconds)} ms.");
        Require(transitionMax <= TransitionFrameBudgetMilliseconds,
            $"Transition max frame was {Format(transitionMax)} ms; budget is {Format(TransitionFrameBudgetMilliseconds)} ms.");

        var renderer = ProjectSettings.GetSetting("rendering/renderer/rendering_method").AsString();
        var vsync = DisplayServer.WindowGetVsyncMode();
        var gpuMetric = hasNativeGpuTiming ? "native" : "force_draw_sync_upper_bound";
        GD.Print(
            $"T8_PERFORMANCE_PASS duration_s={Format(durationSeconds)} resolution=1920x1080 " +
            $"renderer={renderer} vsync={vsync} gpu_metric={gpuMetric} cpu_p95_ms={Format(cpuP95)} " +
            $"gpu_p95_ms={Format(gpuP95)} combat_wall_p95_ms={Format(wallP95)} " +
            $"transition_max_ms={Format(transitionMax)} combat_frames={_combatWallMilliseconds.Count} " +
            $"transition_frames={_transitionWallMilliseconds.Count} " +
            $"draw_calls_p95={Format(drawCallsP95)} primitives_p95={Format(primitivesP95)} " +
            $"mutations={_coveredMutations.Count} screenshots={_phaseScreenshots.Count} " +
            $"hit_stop_disabled=1 attacks={_player.MeleeAttackStartCount} " +
            $"stage_base={_player.GetMeleeStageCount(MeleeAttackKind.Base)} " +
            $"stage_piercing={_player.GetMeleeStageCount(MeleeAttackKind.Piercing)} " +
            $"stage_whirling_first={_player.GetMeleeStageCount(MeleeAttackKind.WhirlingFirst)} " +
            $"stage_whirling_second={_player.GetMeleeStageCount(MeleeAttackKind.WhirlingSecond)} " +
            $"sweep_samples={_player.BladeSweepSampleCount} " +
            $"shape_queries={_playerHitbox.SweepQueryCount} " +
            $"returned_colliders={_playerHitbox.ReturnedColliderCount} " +
            $"accepted_hits={_playerHitbox.AcceptedHitCount} " +
            $"feedback_batches={_presentation.FeedbackBatchCount} " +
            $"controlled_targets={_controlledTargets.Count} " +
            $"synthetic_hurtboxes={SyntheticHurtboxCount} " +
            $"synthetic_queries={_syntheticFixtureQueries} " +
            $"synthetic_colliders={_syntheticFixtureColliders} " +
            $"synthetic_max_ms={Format(_syntheticFixtureMaxMilliseconds)} " +
            $"screenshot_dir={_screenshotDirectory}");
    }

    /// <summary>
    /// Fails the run when the route measured frame time without actually
    /// performing attacks, sweeps, or collision queries. Without this, an
    /// idle or paused route reports a flattering p95 it never earned.
    /// </summary>
    private void ValidateCombatWorkOccurred()
    {
        Require(_player.MeleeAttackStartCount > 0,
            "The performance route measured frame time without starting a single melee attack.");
        foreach (var kind in new[]
                 {
                     MeleeAttackKind.Base,
                     MeleeAttackKind.Piercing,
                     MeleeAttackKind.WhirlingFirst,
                     MeleeAttackKind.WhirlingSecond,
                 })
        {
            Require(_player.GetMeleeStageCount(kind) > 0,
                $"The performance route never ran the {kind} attack stage " +
                $"(attacks_requested={_attacksRequested}).");
        }

        Require(_player.BladeSweepSampleCount > 0,
            "No blade sweep samples were taken; the route never opened a damage window.");
        Require(_playerHitbox.SweepQueryCount > 0,
            "No collision shape queries were issued during the measured route.");
        Require(_playerHitbox.ReturnedColliderCount > 0,
            "Collision queries ran but never returned a collider; the route swept empty space.");
        Require(_playerHitbox.AcceptedHitCount > 0,
            "Collision queries returned colliders but no hit was ever accepted.");
        Require(_presentation.FeedbackBatchCount > 0,
            "Accepted hits produced no feedback batch; the presentation path never ran.");

        // Budget: the resolver must issue exactly the fixed base/middle/tip
        // query trio per sample. Any drift means per-frame query cost grew.
        var expectedQueries = _player.BladeSweepSampleCount * QueriesPerSweepSample;
        Require(_playerHitbox.SweepQueryCount == expectedQueries,
            $"Sweep query count {_playerHitbox.SweepQueryCount} did not match the budgeted " +
            $"{QueriesPerSweepSample} queries per sample (expected {expectedQueries} for " +
            $"{_player.BladeSweepSampleCount} samples).");

        for (var index = 0; index < _controlledTargets.Count; index++)
        {
            var (target, health) = _controlledTargets[index];
            var valid = GodotObject.IsInstanceValid(target);
            // Compare against MaxHealth rather than a snapshot: HealthComponent
            // populates CurrentHealth in _Ready, which has not run yet when the
            // targets are constructed before the first frame.
            Require(valid && health.CurrentHealth < health.MaxHealth,
                $"Controlled target {index} was never damaged; the route's attacks did not connect " +
                $"(valid={valid}, max_health={Format(valid ? health.MaxHealth : -1.0f)}, " +
                $"current_health={Format(valid ? health.CurrentHealth : -1.0f)}, " +
                $"offset={(index == 0 ? _recordedMidBladeOffset : _recordedTipOffset)}, " +
                $"attacks={_player.MeleeAttackStartCount}, " +
                $"accepted_hits={_playerHitbox.AcceptedHitCount}, " +
                $"observed_reach={Format(_recordedBestReach)} m).");
        }

        Require(_syntheticFixtureRan, "The bounded synthetic query fixture did not run.");
        Require(_syntheticFixtureQueries > 0,
            "The synthetic query fixture issued no queries.");
        Require(_syntheticFixtureColliders > 0,
            "The synthetic query fixture returned no colliders.");
        Require(
            _syntheticFixtureColliders <= _syntheticFixtureQueries * Hitbox3D.MaximumQueryResults,
            $"The synthetic fixture returned {_syntheticFixtureColliders} colliders, exceeding the " +
            $"{Hitbox3D.MaximumQueryResults}-result cap across {_syntheticFixtureQueries} queries.");
        Require(_syntheticFixtureMaxMilliseconds < CpuBudgetMilliseconds,
            $"The bounded {SyntheticHurtboxCount}-hurtbox query fixture cost " +
            $"{Format(_syntheticFixtureMaxMilliseconds)} ms, over the {Format(CpuBudgetMilliseconds)} ms budget.");

        Require(Mathf.IsZeroApprox(_presentation.HitStopSeconds),
            "Hit-stop was not disabled during the measurement phase.");
    }

    private static double ParseDuration(string[] args)
    {
        const string prefix = "--t8-performance-duration=";
        var value = args.FirstOrDefault(argument => argument.StartsWith(prefix, StringComparison.Ordinal));
        if (value is null)
        {
            return DefaultDurationSeconds;
        }

        Require(
            double.TryParse(value[prefix.Length..], NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds) &&
            seconds >= 10.0,
            "Performance duration must be at least 10 seconds.");
        return seconds;
    }

    private static double ElapsedSeconds(ulong startedUsec)
    {
        return (Time.GetTicksUsec() - startedUsec) / 1_000_000.0;
    }

    private static double Percentile(IEnumerable<double> samples, double percentile)
    {
        var ordered = samples.OrderBy(value => value).ToArray();
        Require(ordered.Length > 0, "Cannot calculate a percentile without samples.");
        var index = Math.Clamp((int)Math.Ceiling(percentile * ordered.Length) - 1, 0, ordered.Length - 1);
        return ordered[index];
    }

    private static string Format(double value)
    {
        return value.ToString("0.###", CultureInfo.InvariantCulture);
    }

    private static void KillLivingEnemies(Node3D container)
    {
        foreach (var enemy in container.GetChildren().OfType<EnemyBase>().ToArray())
        {
            enemy.Health.ApplyDamage(9999.0f);
        }
    }

    private void CapturePhaseScreenshot(RunPhase phase, string fileStem)
    {
        if (_phaseScreenshots.ContainsKey(phase))
        {
            return;
        }

        _phaseScreenshotFrames.TryGetValue(phase, out var stableFrames);
        stableFrames++;
        _phaseScreenshotFrames[phase] = stableFrames;
        // TransitionII can validly complete after two physics frames once the
        // navigation map is ready. Its first rendered frame is the artifact
        // under test; combat phases still wait for three stable frames.
        var requiredStableFrames = phase == RunPhase.TransitionII ? 1 : 3;
        if (stableFrames < requiredStableFrames)
        {
            return;
        }

        var resourcePath = $"user://t8-performance-smoke/{fileStem}.png";
        var image = GetViewport().GetTexture().GetImage();
        var error = image.SavePng(ProjectSettings.GlobalizePath(resourcePath));
        Require(error == Error.Ok, $"Could not save {phase} screenshot: {error}.");
        _phaseScreenshots.Add(phase, resourcePath);
        // PNG encoding is harness overhead, not game frame time. Reset the
        // wall-clock baseline so screenshot I/O cannot fail the transition budget.
        _previousFrameUsec = Time.GetTicksUsec();
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}
