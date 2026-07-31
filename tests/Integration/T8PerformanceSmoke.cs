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
using ShiftingArena.Run;
using ShiftingArena.Ui;

namespace ShiftingArena.Tests.Integration;

public partial class T8PerformanceSmoke : Node
{
    private const double DefaultDurationSeconds = 60.0;
    private const double CpuBudgetMilliseconds = 12.0;
    private const double GpuBudgetMilliseconds = 12.0;
    private const double TransitionFrameBudgetMilliseconds = 33.3;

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
            var elapsed = ElapsedSeconds(startedUsec);
            SampleFrame(controller.CurrentPhase, elapsed);
            DriveRoute(controller, encounter, enemies, elapsed);
        }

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
            $"screenshot_dir={_screenshotDirectory}");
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
