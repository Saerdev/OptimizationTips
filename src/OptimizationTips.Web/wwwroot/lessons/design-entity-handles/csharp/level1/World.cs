// An enemy walking towards the base. Turrets and projectiles that want to hurt it hold a reference to it.
public sealed class Enemy
{
    public int Id;
    public Vec2 Position;
    public float Speed;
    public int Health;
    public Enemy Leader;    // null for a squad leader
}

public sealed class Turret
{
    public Vec2 Position;
    public Enemy Target;    // null when idle
    public int Cooldown;    // frames until it can fire again
}

// A homing projectile: it flies towards its target every frame until it hits.
public sealed class Projectile
{
    public Vec2 Position;
    public Enemy Target;
    public bool Done;
}

// The world owns every entity. Its lists are the single source of truth for what exists.
public sealed class World
{
    public List<Enemy> Enemies { get; } = new();
    public List<Turret> Turrets { get; } = new();
    public List<Projectile> Projectiles { get; } = new();

    public Enemy Spawn(int id, EnemySpawn spawn, Enemy leader)
    {
        var enemy = new Enemy
        {
            Id = id,
            Position = new Vec2(spawn.X, spawn.Y),
            Speed = spawn.Speed,
            Health = spawn.Health,
            Leader = leader,
        };
        Enemies.Add(enemy);
        return enemy;
    }

    // A reference only says "this object existed once". The enemy may have been killed, or have
    // reached the base, since someone stored it, so ask the world whether it still has it.
    public bool IsAlive(Enemy enemy) => enemy != null && Enemies.Contains(enemy);

    public void Destroy(Enemy enemy) => Enemies.Remove(enemy);
}
