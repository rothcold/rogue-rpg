using System;
using System.Collections.Generic;
using Godot;
using ShiftingArena.Cameras;
using ShiftingArena.Combat;
using ShiftingArena.Enemies;
using ShiftingArena.Run;

namespace ShiftingArena.Presentation;

public partial class PresentationDirector : Node
{
    private const int MixRate = 22050;

    [Export] public float HitStopSeconds { get; set; } = 0.05f;
    [Export] public float HitImpactStrength { get; set; } = 0.05f;
    [Export] public float HitImpactSeconds { get; set; } = 0.08f;

    private readonly Dictionary<string, AudioStreamWav> _tones = new();
    private readonly List<Vector3> _pendingHitAnchors = new();
    private RunController _runController = null!;
    private CameraRig3D _cameraRig = null!;
    private Node3D _player = null!;
    private ColorRect _transitionOverlay = null!;
    private Label _transitionTitle = null!;
    private Label _transitionSubtitle = null!;
    private ColorRect _screenFlash = null!;
    private Label _objectiveLabel = null!;
    private ColorRect _bossHud = null!;
    private ProgressBar _bossHealth = null!;
    private Label _resultLabel = null!;
    private MeshInstance3D _bossFloorGlow = null!;
    private DirectionalLight3D _keyLight = null!;
    private AudioStreamPlayer[] _audioPlayers = [];
    private RunPhase _observedPhase = RunPhase.Boot;
    private RunPhase _terminalResult = RunPhase.Boot;
    private int _nextAudioPlayer;
    private float _bannerRemaining;
    private float _flashRemaining;
    private Color _flashColor = Colors.Transparent;

    public string LastCue { get; private set; } = string.Empty;
    public int CueCount { get; private set; }

    /// <summary>Run-cumulative per-physics-tick hit feedback batches emitted.</summary>
    public int FeedbackBatchCount { get; private set; }
    public bool BossPaletteActive { get; private set; }
    public bool BossHudVisible => _bossHud.Visible;

    public override void _EnterTree()
    {
        ProcessMode = ProcessModeEnum.Always;
    }

    public override void _Ready()
    {
        _runController = GetNode<RunController>("../RunController");
        _cameraRig = GetNode<CameraRig3D>("../CameraRig");
        _player = GetNode<Node3D>("../Player");
        GetNode<Hitbox3D>("../Player/AttackHitbox").HitConfirmed += OnPlayerHitConfirmed;
        _transitionOverlay = GetNode<ColorRect>("../HUD/TransitionOverlay");
        _transitionTitle = GetNode<Label>("../HUD/TransitionOverlay/Title");
        _transitionSubtitle = GetNode<Label>("../HUD/TransitionOverlay/Subtitle");
        _screenFlash = GetNode<ColorRect>("../HUD/ScreenFlash");
        _objectiveLabel = GetNode<Label>("../HUD/RunHUD/Objective");
        _bossHud = GetNode<ColorRect>("../HUD/BossHUD");
        _bossHealth = GetNode<ProgressBar>("../HUD/BossHUD/HealthBar");
        _resultLabel = GetNode<Label>("../HUD/ResultsOverlay/Result");
        _bossFloorGlow = GetNode<MeshInstance3D>("../BossFloorGlow");
        _keyLight = GetNode<DirectionalLight3D>("../DirectionalLight3D");
        _audioPlayers =
        [
            GetNode<AudioStreamPlayer>("Audio0"),
            GetNode<AudioStreamPlayer>("Audio1"),
            GetNode<AudioStreamPlayer>("Audio2"),
        ];

        _transitionOverlay.Visible = false;
        _screenFlash.Visible = false;
        _bossHud.Visible = false;
        _bossFloorGlow.Visible = false;
        ApplyPhasePresentation(_runController.CurrentPhase);
    }

    public override void _Process(double delta)
    {
        var frameSeconds = (float)delta;
        if (_runController.CurrentPhase != _observedPhase)
        {
            _observedPhase = _runController.CurrentPhase;
            ApplyPhasePresentation(_observedPhase);
        }

        if (_bannerRemaining > 0.0f)
        {
            _bannerRemaining -= frameSeconds;
            _transitionOverlay.Modulate = new Color(1.0f, 1.0f, 1.0f, Mathf.Clamp(_bannerRemaining * 2.5f, 0.0f, 1.0f));
            if (_bannerRemaining <= 0.0f)
            {
                _transitionOverlay.Visible = false;
                _transitionOverlay.Modulate = Colors.White;
            }
        }

        if (_flashRemaining > 0.0f)
        {
            _flashRemaining -= frameSeconds;
            var alpha = Mathf.Clamp(_flashRemaining * 4.0f, 0.0f, 0.32f);
            _screenFlash.Color = new Color(_flashColor.R, _flashColor.G, _flashColor.B, alpha);
            if (_flashRemaining <= 0.0f)
            {
                _screenFlash.Visible = false;
            }
        }

        UpdateBossHud();
    }

    public override void _PhysicsProcess(double delta)
    {
        FlushPendingHitBatch();
    }

    public override void _ExitTree()
    {
        if (GetNodeOrNull<Hitbox3D>("../Player/AttackHitbox") is { } attackHitbox)
        {
            attackHitbox.HitConfirmed -= OnPlayerHitConfirmed;
        }
        _pendingHitAnchors.Clear();
        foreach (var player in _audioPlayers)
        {
            player.Stop();
            player.Stream = null;
        }
        foreach (var stream in _tones.Values)
        {
            stream.Dispose();
        }
        _tones.Clear();
    }

    public void PlayPlayerAttack(bool piercing)
    {
        PlayCue(
            piercing ? "player_pierce" : "player_slash",
            piercing ? 440.0f : 310.0f,
            piercing ? 660.0f : 230.0f,
            0.09f,
            -8.0f);
    }

    public void PlayRoll()
    {
        PlayCue("player_roll", 190.0f, 110.0f, 0.14f, -10.0f);
    }

    public void PlayWhirl()
    {
        PlayCue("mutation_whirl", 380.0f, 760.0f, 0.16f, -7.0f);
        Flash(new Color(0.25f, 0.75f, 1.0f), 0.1f);
    }

    public void PlayAftershock()
    {
        PlayCue("mutation_aftershock", 105.0f, 55.0f, 0.24f, -5.0f);
        Flash(new Color(0.2f, 0.95f, 0.65f), 0.18f);
        _cameraRig.RequestShake(0.16f, 0.12f);
    }

    public void PlayMutationSelected()
    {
        PlayCue("mutation_selected", 520.0f, 880.0f, 0.22f, -7.0f);
    }

    public void PlayPlayerHurt()
    {
        PlayCue("player_hurt", 125.0f, 72.0f, 0.2f, -4.0f);
        Flash(new Color(1.0f, 0.08f, 0.12f), 0.22f);
        _cameraRig.RequestShake(0.24f, 0.16f);
    }

    /// <summary>
    /// Kept only so <c>PlayerController.OnHitConfirmed</c>'s existing
    /// no-argument call site keeps compiling. Player hit confirmation is
    /// driven entirely by the direct <c>AttackHitbox.HitConfirmed</c>
    /// subscription below, which batches same-tick hits (with their real
    /// anchors) into exactly one audio/flash/camera/hit-stop response
    /// instead of firing once per accepted target.
    /// </summary>
    public void PlayHitConfirm()
    {
    }

    private void OnPlayerHitConfirmed(string tag, Vector3 position)
    {
        _pendingHitAnchors.Add(position);
    }

    /// <summary>
    /// Emits exactly one audio/flash/camera-impulse/hit-stop response for
    /// every hit accepted since the last flush, regardless of how many
    /// targets were hit in that physics tick. Runs one tick after the hits
    /// it batches so it sees every same-tick <c>HitConfirmed</c> signal
    /// before deciding the batch is complete.
    /// </summary>
    private void FlushPendingHitBatch()
    {
        if (_pendingHitAnchors.Count == 0)
        {
            return;
        }

        var average = Vector3.Zero;
        foreach (var anchor in _pendingHitAnchors)
        {
            average += anchor;
        }
        average /= _pendingHitAnchors.Count;
        _pendingHitAnchors.Clear();
        FeedbackBatchCount++;

        PlayCue("hit_confirm", 760.0f, 420.0f, 0.06f, -10.0f);
        Flash(new Color(1.0f, 0.82f, 0.32f), 0.06f);

        var planarOffset = average - _player.GlobalPosition;
        planarOffset.Y = 0.0f;
        var impactDirection = planarOffset.LengthSquared() > 0.0001f
            ? -planarOffset.Normalized()
            : Vector3.Zero;
        _cameraRig.RequestImpact(impactDirection, HitImpactStrength, HitImpactSeconds);
        _cameraRig.RequestShake(0.07f, 0.05f);
        _runController.RequestHitStop(HitStopSeconds);
    }

    public void PlayEnemyWindup(bool ranged, bool boss)
    {
        var cue = boss
            ? ranged ? "boss_ranged_windup" : "boss_melee_windup"
            : ranged ? "shooter_windup" : "chaser_windup";
        PlayCue(cue, ranged ? 520.0f : 185.0f, ranged ? 720.0f : 145.0f, boss ? 0.2f : 0.12f, -12.0f);
    }

    public void PlayEnemyAttack(bool ranged, bool boss)
    {
        PlayCue(
            boss ? ranged ? "boss_projectile" : "boss_slash" : ranged ? "enemy_projectile" : "enemy_slash",
            ranged ? 610.0f : 155.0f,
            ranged ? 330.0f : 90.0f,
            boss ? 0.18f : 0.1f,
            boss ? -6.0f : -10.0f);
    }

    private void ApplyPhasePresentation(RunPhase phase)
    {
        _objectiveLabel.Text = phase switch
        {
            RunPhase.Title => "PRESS START TO ENTER",
            RunPhase.ActI => "CLEAR THE ARENA · WATCH THE SWEEP",
            RunPhase.Mutation1 => "CHOOSE ONE COMBAT MUTATION",
            RunPhase.TransitionII => "STAND ON THE SAFE PAD",
            RunPhase.MutationPractice => "TEST YOUR NEW MOVE",
            RunPhase.MiniBoss => "READ THE TELEGRAPH · FINISH IT",
            RunPhase.Victory => "ARENA CONQUERED",
            RunPhase.Defeat => "RUN ENDED",
            RunPhase.Results => "PRESS ENTER TO RUN AGAIN",
            RunPhase.Failed => "RESTART TO RECOVER",
            _ => string.Empty,
        };

        if (phase == RunPhase.TransitionII)
        {
            SetBossPalette(true);
            ShowBanner("ARENA SHIFTING", "MOVE TO THE LIT SAFE PAD", 1.15f);
            PlayCue("arena_shift", 95.0f, 42.0f, 0.5f, -4.0f);
            Flash(new Color(0.9f, 0.12f, 0.18f), 0.28f);
        }
        else if (phase == RunPhase.MiniBoss)
        {
            SetBossPalette(true);
            ShowBanner("FINAL TEST", "MELEE OR PROJECTILE · READ THEN ROLL", 1.3f);
            PlayCue("boss_arrival", 72.0f, 160.0f, 0.55f, -4.0f);
        }
        else if (phase == RunPhase.Victory)
        {
            _terminalResult = RunPhase.Victory;
            ShowBanner("VICTORY", "THE ARENA YIELDS", 1.0f);
            PlayCue("victory", 440.0f, 880.0f, 0.45f, -4.0f);
        }
        else if (phase == RunPhase.Defeat)
        {
            _terminalResult = RunPhase.Defeat;
            ShowBanner("DEFEAT", "ADAPT AND TRY AGAIN", 1.0f);
            PlayCue("defeat", 220.0f, 70.0f, 0.45f, -4.0f);
        }
        else if (phase == RunPhase.Results)
        {
            _resultLabel.Text = _terminalResult == RunPhase.Victory
                ? "ARENA CONQUERED"
                : "RUN ENDED";
        }
        else if (phase is RunPhase.Title or RunPhase.ActI)
        {
            SetBossPalette(false);
        }
    }

    private void SetBossPalette(bool active)
    {
        BossPaletteActive = active;
        _bossFloorGlow.Visible = active;
        _keyLight.LightColor = active
            ? new Color(1.0f, 0.56f, 0.62f)
            : new Color(0.82f, 0.9f, 1.0f);
        _keyLight.LightEnergy = active ? 1.75f : 1.4f;
    }

    private void UpdateBossHud()
    {
        if (_runController.CurrentPhase != RunPhase.MiniBoss)
        {
            _bossHud.Visible = false;
            return;
        }

        MiniBoss? boss = null;
        foreach (var child in GetNode<Node3D>("../EnemyContainer").GetChildren())
        {
            if (child is MiniBoss candidate)
            {
                boss = candidate;
                break;
            }
        }

        _bossHud.Visible = boss is not null;
        if (boss is null)
        {
            return;
        }

        _bossHealth.MaxValue = boss.Health.MaxHealth;
        _bossHealth.Value = boss.Health.CurrentHealth;
    }

    private void ShowBanner(string title, string subtitle, float duration)
    {
        _transitionTitle.Text = title;
        _transitionSubtitle.Text = subtitle;
        _transitionOverlay.Visible = true;
        _transitionOverlay.Modulate = Colors.White;
        _bannerRemaining = duration;
    }

    private void Flash(Color color, float duration)
    {
        _flashColor = color;
        _flashRemaining = Mathf.Max(_flashRemaining, duration);
        _screenFlash.Visible = true;
    }

    private void PlayCue(string cue, float startFrequency, float endFrequency, float duration, float volumeDb)
    {
        LastCue = cue;
        CueCount++;
        if (!_tones.TryGetValue(cue, out var stream))
        {
            stream = BuildTone(startFrequency, endFrequency, duration);
            _tones[cue] = stream;
        }

        var player = _audioPlayers[_nextAudioPlayer];
        _nextAudioPlayer = (_nextAudioPlayer + 1) % _audioPlayers.Length;
        player.Stream = stream;
        player.VolumeDb = volumeDb;
        if (!string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase))
        {
            player.Play();
        }
    }

    private static AudioStreamWav BuildTone(float startFrequency, float endFrequency, float duration)
    {
        var sampleCount = Mathf.Max(1, Mathf.CeilToInt(MixRate * duration));
        var data = new byte[sampleCount * 2];
        var phase = 0.0;
        for (var sample = 0; sample < sampleCount; sample++)
        {
            var progress = sample / (float)sampleCount;
            var frequency = Mathf.Lerp(startFrequency, endFrequency, progress);
            phase += Math.Tau * frequency / MixRate;
            var attack = Mathf.Clamp(progress / 0.08f, 0.0f, 1.0f);
            var release = Mathf.Clamp((1.0f - progress) / 0.3f, 0.0f, 1.0f);
            var envelope = attack * release;
            var value = (short)(Math.Sin(phase) * envelope * short.MaxValue * 0.32);
            data[sample * 2] = (byte)(value & 0xff);
            data[(sample * 2) + 1] = (byte)((value >> 8) & 0xff);
        }

        return new AudioStreamWav
        {
            Format = AudioStreamWav.FormatEnum.Format16Bits,
            MixRate = MixRate,
            Stereo = false,
            Data = data,
        };
    }
}
