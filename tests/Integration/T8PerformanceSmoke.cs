using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Godot;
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
                if (!_firstWaveKilled &&
                    elapsedSeconds >= _durationSeconds * 0.20 &&
                    encounter.LivingEnemyCount == 1)
                {
                    KillLivingEnemies(enemies);
                    _firstWaveKilled = true;
                }
                else if (_firstWaveKilled &&
                    !_secondWaveKilled &&
                    elapsedSeconds >= _durationSeconds * (22.0 / 60.0) &&
                    encounter.LivingEnemyCount == 2)
                {
                    KillLivingEnemies(enemies);
                    _secondWaveKilled = true;
                }
                break;
            case RunPhase.Mutation1 when !_mutationSelected:
                GetNode<MutationSelectUI>("../HUD/MutationOverlay").ConfirmSelection(0);
                _mutationSelected = true;
                break;
            case RunPhase.TransitionII:
                _sawTransition = true;
                break;
            case RunPhase.MutationPractice:
                _sawPractice = true;
                if (!_practiceKilled &&
                    elapsedSeconds >= _durationSeconds * 0.70 &&
                    encounter.LivingEnemyCount == 2)
                {
                    KillLivingEnemies(enemies);
                    _practiceKilled = true;
                }
                break;
            case RunPhase.MiniBoss:
                _sawBoss = true;
                if (!_bossKilled &&
                    elapsedSeconds >= _durationSeconds * (58.0 / 60.0) &&
                    encounter.LivingEnemyCount == 1)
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
            "The fixed route did not cover ACT I, transition, mutation practice, and mini boss.");
        Require(_combatCpuMilliseconds.Count >= 120, "CPU timing returned too few valid combat samples.");
        Require(
            _combatGpuMilliseconds.Count >= 120 ||
            _combatGpuSynchronizedUpperBoundMilliseconds.Count >= 120,
            "GPU timing returned too few native or synchronized samples.");
        Require(_transitionWallMilliseconds.Count > 0, "The arena transition produced no visible-frame samples.");

        var cpuP95 = Percentile(_combatCpuMilliseconds, 0.95);
        var hasNativeGpuTiming = _combatGpuMilliseconds.Count >= 120;
        var gpuP95 = Percentile(
            hasNativeGpuTiming
                ? _combatGpuMilliseconds
                : _combatGpuSynchronizedUpperBoundMilliseconds,
            0.95);
        var wallP95 = Percentile(_combatWallMilliseconds, 0.95);
        var transitionMax = _transitionWallMilliseconds.Max();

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
            $"transition_frames={_transitionWallMilliseconds.Count}");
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

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}
