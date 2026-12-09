// Entity component system with archetypes: entities with exactly the same set of components
// share a table (an Archetype). Each table has one packed column per component it contains,
// so row i of every column belongs to the same entity and there are no gaps.
// A system asks the world for the tables that have what it needs and loops over them.

[Flags]
public enum Components
{
    None = 0,
    Transform = 1 << 0,
    MeshRenderer = 1 << 1,
    Collider = 1 << 2,
    Velocity = 1 << 3,
    Health = 1 << 4,
    SpawnPoint = 1 << 5,
    Spinner = 1 << 6,
    Seeker = 1 << 7,
    Mover = 1 << 8,         // tag: no data, "this entity moves by its velocity"
    LavaDamage = 1 << 9,    // tag: "lava hurts this entity"
    Regeneration = 1 << 10,
    ShadowCaster = 1 << 11,
    AudioSource = 1 << 12,
    Poisoned = 1 << 13,     // NEW
}

public struct Transform { public float X, Y, Rotation; }
public struct MeshRenderer { public int Mesh, Layer; }
public struct Collider { public float Radius; }
public struct ShadowCaster { public float Size; }
public struct AudioSource { public int Clip; public float Volume; }
public struct Velocity { public float X, Y; }
public struct Health { public float Current, Max; }
public struct SpawnPoint { public float X, Y; }
public struct Spinner { public float Speed; }
public struct Seeker { public float Acceleration, MaxSpeed; }
public struct Regeneration { public float PerSecond; }
public struct Poisoned { public int FramesLeft; }   // NEW: 0 = worn off, now immune

public sealed class Archetype
{
    public readonly Components Mask;
    public int Count;

    // A column per component in Mask; null for the ones this archetype doesn't have.
    public int[] Entities;
    public Transform[] Transforms;
    public MeshRenderer[] Renderers;
    public Collider[] Colliders;
    public ShadowCaster[] Shadows;
    public AudioSource[] Audio;
    public Velocity[] Velocities;
    public Health[] Healths;
    public SpawnPoint[] SpawnPoints;
    public Spinner[] Spinners;
    public Seeker[] Seekers;
    public Regeneration[] Regenerations;
    public Poisoned[] Poisons;   // NEW

    public Archetype(Components mask, int capacity)
    {
        Mask = mask;
        Entities = new int[capacity];
        Resize(capacity);
    }

    public bool Has(Components required) => (Mask & required) == required;

    // Appends a row for a new entity and returns its index.
    public int Add(int entity)
    {
        if (Count == Entities.Length)
            EnsureCapacity(Math.Max(16, Count * 2));
        Entities[Count] = entity;
        return Count++;
    }

    public void EnsureCapacity(int capacity)
    {
        if (capacity <= Entities.Length) return;
        Array.Resize(ref Entities, capacity);
        Resize(capacity);
    }

    void Resize(int capacity)
    {
        Column(ref Transforms, Components.Transform, capacity);
        Column(ref Renderers, Components.MeshRenderer, capacity);
        Column(ref Colliders, Components.Collider, capacity);
        Column(ref Shadows, Components.ShadowCaster, capacity);
        Column(ref Audio, Components.AudioSource, capacity);
        Column(ref Velocities, Components.Velocity, capacity);
        Column(ref Healths, Components.Health, capacity);
        Column(ref SpawnPoints, Components.SpawnPoint, capacity);
        Column(ref Spinners, Components.Spinner, capacity);
        Column(ref Seekers, Components.Seeker, capacity);
        Column(ref Regenerations, Components.Regeneration, capacity);
        Column(ref Poisons, Components.Poisoned, capacity); // NEW
    }

    // NEW: copies one entity's row into another table (every column both tables have).
    public int MoveRowTo(int row, Archetype target)
    {
        int to = target.Add(Entities[row]);
        Copy(Transforms, target.Transforms, row, to);
        Copy(Renderers, target.Renderers, row, to);
        Copy(Colliders, target.Colliders, row, to);
        Copy(Shadows, target.Shadows, row, to);
        Copy(Audio, target.Audio, row, to);
        Copy(Velocities, target.Velocities, row, to);
        Copy(Healths, target.Healths, row, to);
        Copy(SpawnPoints, target.SpawnPoints, row, to);
        Copy(Spinners, target.Spinners, row, to);
        Copy(Seekers, target.Seekers, row, to);
        Copy(Regenerations, target.Regenerations, row, to);
        Copy(Poisons, target.Poisons, row, to);
        return to;
    }

    // NEW: swap-remove. The last row moves into the gap; returns the entity that moved, or -1.
    public int RemoveRow(int row)
    {
        int last = --Count;
        if (row == last) return -1;
        Entities[row] = Entities[last];
        CopyRow(last, row);
        return Entities[row];
    }

    void CopyRow(int from, int to)
    {
        Copy(Transforms, Transforms, from, to);
        Copy(Renderers, Renderers, from, to);
        Copy(Colliders, Colliders, from, to);
        Copy(Shadows, Shadows, from, to);
        Copy(Audio, Audio, from, to);
        Copy(Velocities, Velocities, from, to);
        Copy(Healths, Healths, from, to);
        Copy(SpawnPoints, SpawnPoints, from, to);
        Copy(Spinners, Spinners, from, to);
        Copy(Seekers, Seekers, from, to);
        Copy(Regenerations, Regenerations, from, to);
        Copy(Poisons, Poisons, from, to);
    }

    static void Copy<T>(T[] from, T[] to, int fromRow, int toRow)
    {
        if (from != null && to != null) to[toRow] = from[fromRow];
    }

    void Column<T>(ref T[] column, Components component, int capacity)
    {
        if (Has(component)) Array.Resize(ref column, capacity);
    }
}

// Where an entity's data lives: which table, which row.
public readonly record struct EntityLocation(Archetype Archetype, int Row);

public sealed class World
{
    readonly Dictionary<Components, Archetype> byMask = new();
    readonly Dictionary<(Components, Components), List<Archetype>> queries = new();
    public List<Archetype> Archetypes { get; } = new();
    public List<EntityLocation> Locations { get; } = new(); // indexed by entity id

    public LavaPool[] Lava;
    public float PlayerX, PlayerY;
    public int Deaths;
    public int Infected; // NEW

    public EntityLocation CreateEntity(Components components)
    {
        var archetype = Table(components);
        var location = new EntityLocation(archetype, archetype.Add(Locations.Count));
        Locations.Add(location);
        return location;
    }

    // NEW: a structural change. The entity's component set changes, so its row moves to the
    // table for the new set, and the old table fills the gap with its last row.
    public EntityLocation AddComponent(int entity, Components component)
    {
        var (from, row) = Locations[entity];
        var to = Table(from.Mask | component);
        int newRow = from.MoveRowTo(row, to);
        int moved = from.RemoveRow(row);
        if (moved >= 0) Locations[moved] = new EntityLocation(from, row);
        return Locations[entity] = new EntityLocation(to, newRow);
    }

    public bool Has(int entity, Components required) => Locations[entity].Archetype.Has(required);

    // The table for exactly this set of components, created on first use.
    public Archetype Table(Components components, int capacity = 16)
    {
        if (!byMask.TryGetValue(components, out var archetype))
        {
            archetype = new Archetype(components, capacity);
            byMask.Add(components, archetype);
            Archetypes.Add(archetype);
            queries.Clear(); // a new table may match existing queries
        }
        archetype.EnsureCapacity(capacity);
        return archetype;
    }

    // Every table that has all the required components (and, NEW, none of the excluded ones).
    // Cached: the answer only changes when a new archetype appears.
    public List<Archetype> Query(Components required, Components excluded = Components.None)
    {
        if (!queries.TryGetValue((required, excluded), out var matches))
        {
            matches = Archetypes.Where(a => a.Has(required) && (a.Mask & excluded) == 0).ToList();
            queries.Add((required, excluded), matches);
        }
        return matches;
    }
}
