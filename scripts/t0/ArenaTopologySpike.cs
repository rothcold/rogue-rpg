using System;
using System.Collections.Generic;
using Godot;

namespace ShiftingArena.T0;

public partial class ArenaTopologySpike : Node3D
{
    private static readonly Vector3 SpawnPoint = new(-6.0f, 0.0f, -3.0f);
    private static readonly Vector3 SafePad = Vector3.Zero;
    private static NavigationMesh? _phaseINavigationMesh;
    private static NavigationMesh? _phaseBossNavigationMesh;

    private readonly List<NavigationRegion3D> _regions = new();
    private Label? _statusLabel;
    private bool _smokeMode;

    public override async void _Ready()
    {
        _statusLabel = GetNode<Label>("HUD/Panel/Status");
        _smokeMode = Array.Exists(OS.GetCmdlineUserArgs(), value => value == "--t0-smoke");
        GetNode<Control>("HUD/Panel").Visible = _smokeMode;

        try
        {
            CreatePhaseRegions();
            if (!_smokeMode)
            {
                SetStatus("T0 READY · real two-root topology retained");
                return;
            }

            await RunTopologySmoke();
            SetStatus("T0 PASS · two authored navigation phases switched");
            GD.Print("T0_TOPOLOGY_PASS");
            if (_smokeMode)
            {
                GetTree().Quit(0);
            }
        }
        catch (Exception exception)
        {
            SetStatus($"T0 FAIL · {exception.Message}");
            GD.PushError($"T0_TOPOLOGY_FAIL: {exception}");
            if (_smokeMode)
            {
                GetTree().Quit(1);
            }
        }
    }

    private void CreatePhaseRegions()
    {
        _regions.Add(CreateRegion(
            "PhaseI",
            _phaseINavigationMesh ??= BuildRectangle(-8.0f, 8.0f, -5.0f, 5.0f)));
        _regions.Add(CreateRegion(
            "PhaseBoss",
            _phaseBossNavigationMesh ??= BuildBossTopology()));

        for (var index = 0; index < _regions.Count; index++)
        {
            _regions[index].Enabled = index == 0;
        }
    }

    private NavigationRegion3D CreateRegion(string name, NavigationMesh mesh)
    {
        var region = new NavigationRegion3D
        {
            Name = name,
            NavigationMesh = mesh,
            Enabled = false,
            UseEdgeConnections = true,
        };

        AddChild(region);
        return region;
    }

    private static NavigationMesh BuildRectangle(float minX, float maxX, float minZ, float maxZ)
    {
        var mesh = new NavigationMesh
        {
            Vertices =
            [
                new Vector3(minX, 0.0f, minZ),
                new Vector3(maxX, 0.0f, minZ),
                new Vector3(maxX, 0.0f, maxZ),
                new Vector3(minX, 0.0f, maxZ),
            ],
        };
        mesh.AddPolygon([0, 1, 2, 3]);
        return mesh;
    }

    private static NavigationMesh BuildBossTopology()
    {
        var mesh = new NavigationMesh
        {
            Vertices =
            [
                new Vector3(-8.0f, 0.0f, -5.0f),
                new Vector3(8.0f, 0.0f, -5.0f),
                new Vector3(8.0f, 0.0f, -1.2f),
                new Vector3(1.6f, 0.0f, -1.2f),
                new Vector3(1.6f, 0.0f, 1.2f),
                new Vector3(8.0f, 0.0f, 1.2f),
                new Vector3(8.0f, 0.0f, 5.0f),
                new Vector3(-8.0f, 0.0f, 5.0f),
                new Vector3(-8.0f, 0.0f, 1.2f),
                new Vector3(-1.6f, 0.0f, 1.2f),
                new Vector3(-1.6f, 0.0f, -1.2f),
                new Vector3(-8.0f, 0.0f, -1.2f),
            ],
        };

        mesh.AddPolygon([0, 1, 2, 3, 10, 11]);
        mesh.AddPolygon([3, 4, 9, 10]);
        mesh.AddPolygon([4, 5, 6, 7, 8, 9]);
        return mesh;
    }

    private async System.Threading.Tasks.Task RunTopologySmoke()
    {
        var map = GetWorld3D().NavigationMap;
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        await ValidateActivePhase(map, 0);

        for (var iteration = 0; iteration < 3; iteration++)
        {
            await SwitchAndValidate(map, 1);
            await SwitchAndValidate(map, 0);
        }
    }

    private async System.Threading.Tasks.Task SwitchAndValidate(Rid map, int targetIndex)
    {
        SetStatus($"T0 · switching to {_regions[targetIndex].Name}…");
        for (var index = 0; index < _regions.Count; index++)
        {
            _regions[index].Enabled = index == targetIndex;
        }

        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        await ValidateActivePhase(map, targetIndex);
    }

    private async System.Threading.Tasks.Task ValidateActivePhase(Rid map, int expectedIndex)
    {
        const int deadlineFrames = 120;
        for (var attempt = 0; attempt < deadlineFrames; attempt++)
        {
            var enabledCount = 0;
            for (var index = 0; index < _regions.Count; index++)
            {
                if (_regions[index].Enabled)
                {
                    enabledCount++;
                }
            }

            var path = NavigationServer3D.MapGetPath(map, SpawnPoint, SafePad, true);
            if (enabledCount == 1 && _regions[expectedIndex].Enabled && path.Length >= 2)
            {
                var startError = path[0].DistanceTo(SpawnPoint);
                var endError = path[^1].DistanceTo(SafePad);
                if (startError <= 0.25f && endError <= 0.25f)
                {
                    return;
                }
            }

            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        }

        throw new InvalidOperationException($"Navigation phase {_regions[expectedIndex].Name} did not become ready.");
    }

    private void SetStatus(string text)
    {
        if (_statusLabel is not null)
        {
            _statusLabel.Text = text;
        }
    }
}
