using System.Collections.Generic;
using System.Linq;
using Godot;
using ShiftingArena.Enemies;
using ShiftingArena.Run;

namespace ShiftingArena.Encounters;

public enum EncounterSlotState
{
    PendingSpawn,
    Alive,
    Killed,
    RecoveryAborted,
}

public partial class EncounterController : Node
{
    private const int BossSlotId = 20;

    private readonly Dictionary<int, EncounterSlotState> _slots = new();
    private RunController _runController = null!;
    private Node3D _container = null!;
    private PackedScene _chaserScene = null!;
    private PackedScene _shooterScene = null!;
    private PackedScene _miniBossScene = null!;
    private RunPhase _observedPhase = RunPhase.Boot;
    private float _timer;
    private int _wave;
    private bool _completionRequested;

    public IReadOnlyDictionary<int, EncounterSlotState> Slots => _slots;
    public int LivingEnemyCount => _slots.Count(pair => pair.Value == EncounterSlotState.Alive);

    public override void _Ready()
    {
        _runController = GetNode<RunController>("../RunController");
        _container = GetNode<Node3D>("../EnemyContainer");
        _chaserScene = GD.Load<PackedScene>("res://scenes/enemies/ChaserEnemy.tscn");
        _shooterScene = GD.Load<PackedScene>("res://scenes/enemies/ShooterEnemy.tscn");
        _miniBossScene = GD.Load<PackedScene>("res://scenes/enemies/MiniBoss.tscn");
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_runController.CurrentPhase != _observedPhase)
        {
            _observedPhase = _runController.CurrentPhase;
            BeginPhase(_observedPhase);
        }

        if (_observedPhase is not RunPhase.ActI and not RunPhase.MutationPractice and not RunPhase.MiniBoss)
        {
            return;
        }

        _timer -= (float)delta;
        if (_timer > 0.0f)
        {
            return;
        }

        if (_observedPhase == RunPhase.ActI)
        {
            TickActI();
        }
        else if (_observedPhase == RunPhase.MutationPractice)
        {
            TickPractice();
        }
        else
        {
            TickMiniBoss();
        }
    }

    internal void ResolveSlotForTest(int slotId, EnemyResolution resolution)
    {
        OnEnemyResolved(slotId, (int)resolution);
    }

    private void BeginPhase(RunPhase phase)
    {
        _slots.Clear();
        _wave = 0;
        _completionRequested = false;
        if (phase == RunPhase.ActI)
        {
            _slots[0] = EncounterSlotState.PendingSpawn;
            _slots[1] = EncounterSlotState.PendingSpawn;
            _slots[2] = EncounterSlotState.PendingSpawn;
            _timer = 0.5f;
        }
        else if (phase == RunPhase.MutationPractice)
        {
            _slots[10] = EncounterSlotState.PendingSpawn;
            _slots[11] = EncounterSlotState.PendingSpawn;
            _timer = 0.5f;
        }
        else if (phase == RunPhase.MiniBoss)
        {
            _slots[BossSlotId] = EncounterSlotState.PendingSpawn;
            _timer = 0.5f;
        }
    }

    private void TickActI()
    {
        if (_wave == 0)
        {
            Spawn(_chaserScene, 0, "SpawnA", false);
            _wave = 1;
            return;
        }

        if (_wave == 1 && IsTerminal(_slots[0]))
        {
            _wave = 2;
            _timer = 0.8f;
            return;
        }

        if (_wave == 2)
        {
            Spawn(_chaserScene, 1, "SpawnB", true);
            Spawn(_shooterScene, 2, "SpawnC", false);
            _wave = 3;
        }

        if (_wave == 3 && AllSlotsTerminal())
        {
            RequestCompletion();
        }
    }

    private void TickPractice()
    {
        if (_wave == 0)
        {
            Spawn(_chaserScene, 10, "SpawnB", false);
            Spawn(_chaserScene, 11, "SpawnA", false);
            _wave = 1;
            return;
        }

        if (_wave == 1 && AllSlotsTerminal())
        {
            RequestCompletion();
        }
    }

    private void TickMiniBoss()
    {
        if (_wave == 0)
        {
            SpawnBoss();
            _wave = 1;
            return;
        }

        if (_wave == 1 && AllSlotsTerminal())
        {
            RequestCompletion();
        }
    }

    private void SpawnBoss()
    {
        var boss = _miniBossScene.Instantiate<EnemyBase>();
        boss.SlotId = BossSlotId;
        _container.AddChild(boss);
        boss.GlobalPosition = GetNode<Marker3D>("../EnemySpawns/SpawnA").GlobalPosition;
        boss.Resolved += OnEnemyResolved;
        _slots[BossSlotId] = EncounterSlotState.Alive;
    }

    private void Spawn(PackedScene scene, int slotId, string markerName, bool teachingSweep)
    {
        var enemy = scene.Instantiate<EnemyBase>();
        enemy.SlotId = slotId;
        if (enemy is ChaserEnemy chaser)
        {
            chaser.TeachingSweep = teachingSweep;
        }
        _container.AddChild(enemy);
        enemy.GlobalPosition = GetNode<Marker3D>($"../EnemySpawns/{markerName}").GlobalPosition;
        enemy.Resolved += OnEnemyResolved;
        _slots[slotId] = EncounterSlotState.Alive;
    }

    private void OnEnemyResolved(int slotId, int resolution)
    {
        if (!_slots.ContainsKey(slotId) || IsTerminal(_slots[slotId]))
        {
            return;
        }

        _slots[slotId] = (EnemyResolution)resolution == EnemyResolution.Killed
            ? EncounterSlotState.Killed
            : EncounterSlotState.RecoveryAborted;
    }

    private void RequestCompletion()
    {
        if (_completionRequested)
        {
            return;
        }

        _completionRequested = true;
        if (_observedPhase == RunPhase.ActI)
        {
            _runController.RequestActCleared();
        }
        else if (_observedPhase == RunPhase.MutationPractice)
        {
            _runController.RequestPracticeCleared();
        }
        else
        {
            _runController.RequestBossDefeated();
        }
    }

    private bool AllSlotsTerminal()
    {
        return _slots.Count > 0 && _slots.Values.All(IsTerminal);
    }

    private static bool IsTerminal(EncounterSlotState state)
    {
        return state is EncounterSlotState.Killed or EncounterSlotState.RecoveryAborted;
    }
}
