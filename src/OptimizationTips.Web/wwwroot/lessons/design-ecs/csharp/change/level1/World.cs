// The engine's object model: a GameObject is a bag of components, and every component
// gets an Update call every frame. New behaviour = a new Component subclass.

public abstract class Component
{
    public GameObject Owner;
    public bool Enabled = true;

    public virtual void Update(float dt) { }

    // NEW: runs after every object has had its Update, for work that needs the whole world to
    // have moved first.
    public virtual void LateUpdate() { }
}

public sealed class GameObject
{
    readonly List<Component> components = new();

    public GameObject(World world) => World = world;

    public World World { get; }

    public T AddComponent<T>(T component) where T : Component
    {
        component.Owner = this;
        components.Add(component);
        return component;
    }

    // Like Unity's GetComponent<T>(): the first component of that type, or null.
    public T GetComponent<T>() where T : Component => components.OfType<T>().FirstOrDefault();

    public void Update(float dt)
    {
        foreach (var component in components)
            if (component.Enabled)
                component.Update(dt);
    }

    public void LateUpdate()
    {
        foreach (var component in components)
            if (component.Enabled)
                component.LateUpdate();
    }
}

public sealed class World
{
    public List<GameObject> Objects { get; } = new();
    public LavaPool[] Lava;
    public float PlayerX, PlayerY;
    public int Deaths;
    public int Frame;                                   // NEW: poison spreads on some frames only
    public int Infected;                                // NEW
    public List<GameObject> Slimes { get; } = new();    // NEW: who poison can spread to

    public GameObject Spawn()
    {
        var gameObject = new GameObject(this);
        Objects.Add(gameObject);
        return gameObject;
    }
}

// ---- Data components: no behaviour of their own.

public sealed class Transform : Component
{
    public float X, Y, Rotation;
}

public sealed class MeshRenderer : Component
{
    public int Mesh;
    public int Layer;
}

public sealed class ShadowCaster : Component
{
    public float Size;
}

public sealed class AudioSource : Component
{
    public int Clip;
    public float Volume;
}

public sealed class Collider : Component
{
    public float Radius;
}

public sealed class Velocity : Component
{
    public float X, Y;
}

public sealed class SpawnPoint : Component
{
    public float X, Y;
}

public sealed class Health : Component
{
    public float Current, Max;

    public void TakeDamage(float amount)
    {
        Current -= amount;
        if (Current > 0) return;

        // Burned up (or poisoned to death): count it, and respawn at full health where the level designer placed it.
        Owner.World.Deaths++;
        Current = Max;
        var spawn = Owner.GetComponent<SpawnPoint>();
        var transform = Owner.GetComponent<Transform>();
        var velocity = Owner.GetComponent<Velocity>();
        transform.X = spawn.X;
        transform.Y = spawn.Y;
        velocity.X = 0;
        velocity.Y = 0;
    }
}
