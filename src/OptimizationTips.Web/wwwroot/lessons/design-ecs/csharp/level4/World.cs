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
    readonly Dictionary<Components, List<Archetype>> queries = new();
    public List<Archetype> Archetypes { get; } = new();
    public List<EntityLocation> Locations { get; } = new(); // indexed by entity id

    public LavaPool[] Lava;
    public float PlayerX, PlayerY;
    public int Deaths;

    public EntityLocation CreateEntity(Components components)
    {
        var archetype = Table(components);
        var location = new EntityLocation(archetype, archetype.Add(Locations.Count));
        Locations.Add(location);
        return location;
    }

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

    // Every table that has all the required components. Cached: the answer only changes
    // when a new archetype appears, which in a running game is rare.
    public List<Archetype> Query(Components required)
    {
        if (!queries.TryGetValue(required, out var matches))
        {
            matches = Archetypes.Where(a => a.Has(required)).ToList();
            queries.Add(required, matches);
        }
        return matches;
    }
}
