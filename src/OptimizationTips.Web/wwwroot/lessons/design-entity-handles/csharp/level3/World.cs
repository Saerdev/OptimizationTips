// A reference to an enemy that can tell when it has gone stale: which slot, and which occupant of that
// slot. Generation 0 is never handed out, so default(EnemyHandle) means "no target".
public readonly record struct EnemyHandle(int Index, int Generation)
{
    public bool IsNone => Generation == 0;
}

// A slot map: enemies live in parallel arrays, one slot each. Destroying an enemy bumps its slot's
// generation, which invalidates every handle to it at once, and puts the slot on a free list for reuse.
public sealed class EnemyPool
{
    public Vec2[] Positions;
    public float[] Speeds;
    public int[] Health;
    public int[] Ids;
    public EnemyHandle[] Leaders;          // default (none) for a squad leader
    public bool[] Occupied;
    int[] generations;
    int[] freeSlots;
    int freeCount;

    public int SlotCount { get; private set; }   // slots ever used; systems walk 0..SlotCount-1
    public int Count { get; private set; }       // enemies alive

    public EnemyPool(int capacity)
    {
        Positions = new Vec2[capacity];
        Speeds = new float[capacity];
        Health = new int[capacity];
        Ids = new int[capacity];
        Leaders = new EnemyHandle[capacity];
        Occupied = new bool[capacity];
        generations = new int[capacity];
        freeSlots = new int[capacity];
    }

    public EnemyHandle Spawn(int id, EnemySpawn spawn, EnemyHandle leader)
    {
        int slot;
        if (freeCount > 0)
        {
            slot = freeSlots[--freeCount];       // reuse a dead enemy's slot; its generation has moved on
        }
        else
        {
            if (SlotCount == Positions.Length) Grow();
            slot = SlotCount++;
            generations[slot] = 1;
        }

        Positions[slot] = new Vec2(spawn.X, spawn.Y);
        Speeds[slot] = spawn.Speed;
        Health[slot] = spawn.Health;
        Ids[slot] = id;
        Leaders[slot] = leader;
        Occupied[slot] = true;
        Count++;
        return new EnemyHandle(slot, generations[slot]);
    }

    // O(1): valid only if nobody has destroyed (and maybe replaced) the occupant since the handle was made.
    public bool IsAlive(EnemyHandle handle) => !handle.IsNone && generations[handle.Index] == handle.Generation;

    public void Destroy(int slot)
    {
        Occupied[slot] = false;
        generations[slot]++;
        freeSlots[freeCount++] = slot;
        Count--;
    }

    public EnemyHandle HandleAt(int slot) => new(slot, generations[slot]);

    void Grow()
    {
        int size = Positions.Length * 2;
        Array.Resize(ref Positions, size);
        Array.Resize(ref Speeds, size);
        Array.Resize(ref Health, size);
        Array.Resize(ref Ids, size);
        Array.Resize(ref Leaders, size);
        Array.Resize(ref Occupied, size);
        Array.Resize(ref generations, size);
        Array.Resize(ref freeSlots, size);
    }
}

public struct Turret
{
    public Vec2 Position;
    public EnemyHandle Target;   // IsNone when idle
    public int Cooldown;
}

// A homing projectile: 16 bytes, stored inline in an array, holding a handle instead of a reference.
public struct Projectile
{
    public Vec2 Position;
    public EnemyHandle Target;
}

public sealed class World
{
    public EnemyPool Enemies;
    public Turret[] Turrets;
    public Projectile[] Projectiles = new Projectile[256];
    public int ProjectileCount;

    public World(int expectedEnemies, int turrets)
    {
        Enemies = new EnemyPool(expectedEnemies);
        Turrets = new Turret[turrets];
    }

    public void Fire(Vec2 from, EnemyHandle target)
    {
        if (ProjectileCount == Projectiles.Length) Array.Resize(ref Projectiles, Projectiles.Length * 2);
        Projectiles[ProjectileCount++] = new Projectile { Position = from, Target = target };
    }
}
