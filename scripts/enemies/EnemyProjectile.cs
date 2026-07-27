using Godot;
using ShiftingArena.Combat;

namespace ShiftingArena.Enemies;

public partial class EnemyProjectile : Area3D
{
    private Vector3 _velocity;
    private float _lifetime = 4.0f;
    private float _damage;
    private bool _spent;

    public void Initialize(Vector3 direction, float speed, float damage)
    {
        _velocity = direction.Normalized() * speed;
        _damage = damage;
    }

    public override void _Ready()
    {
        CollisionLayer = 16;
        CollisionMask = 32;
        AreaEntered += OnAreaEntered;

        var material = new StandardMaterial3D
        {
            AlbedoColor = new Color(1.0f, 0.22f, 0.45f),
            EmissionEnabled = true,
            Emission = new Color(1.0f, 0.04f, 0.2f),
            EmissionEnergyMultiplier = 3.5f,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        };
        var mesh = new SphereMesh
        {
            Radius = 0.2f,
            Height = 0.4f,
            Material = material,
        };
        AddChild(new MeshInstance3D
        {
            Name = "ProjectileVisual",
            Mesh = mesh,
        });
        AddChild(new OmniLight3D
        {
            Name = "ProjectileGlow",
            LightColor = new Color(1.0f, 0.08f, 0.25f),
            LightEnergy = 1.8f,
            OmniRange = 2.4f,
            ShadowEnabled = false,
        });
    }

    public override void _PhysicsProcess(double delta)
    {
        GlobalPosition += _velocity * (float)delta;
        _lifetime -= (float)delta;
        if (_lifetime <= 0.0f)
        {
            QueueFree();
        }
    }

    private void OnAreaEntered(Area3D area)
    {
        if (_spent || area is not Hurtbox3D hurtbox)
        {
            return;
        }

        _spent = true;
        hurtbox.TryReceiveHit(new DamageInfo(
            _damage,
            Faction.Enemy,
            _velocity.Normalized(),
            0.0f,
            "enemy_projectile"));
        QueueFree();
    }
}
