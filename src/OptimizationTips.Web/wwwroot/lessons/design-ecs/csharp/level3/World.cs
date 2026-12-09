// Entity component system, first version: an entity is just an id. Each component type is a
// plain struct stored in its own array, indexed by entity id, and a bit mask per entity says
// which components it has. Behaviour lives in systems (Systems.cs), not in the components.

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

public sealed class World
{
    public int Count;                // entities 0 .. Count-1
    public Components[] Masks;       // which components each entity has

    // One array per component type. Slot e belongs to entity e (unused if it lacks the component).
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

    public LavaPool[] Lava;
    public float PlayerX, PlayerY;
    public int Deaths;

    public World(int capacity)
    {
        Masks = new Components[capacity];
        Transforms = new Transform[capacity];
        Renderers = new MeshRenderer[capacity];
        Colliders = new Collider[capacity];
        Shadows = new ShadowCaster[capacity];
        Audio = new AudioSource[capacity];
        Velocities = new Velocity[capacity];
        Healths = new Health[capacity];
        SpawnPoints = new SpawnPoint[capacity];
        Spinners = new Spinner[capacity];
        Seekers = new Seeker[capacity];
        Regenerations = new Regeneration[capacity];
    }

    public int CreateEntity(Components components)
    {
        int entity = Count++;
        Masks[entity] = components;
        return entity;
    }

    public bool Has(int entity, Components required) => (Masks[entity] & required) == required;
}
