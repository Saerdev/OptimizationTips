// Behaviour components, the prefabs that assemble them, and the frame loop.
// Each behaviour looks up the components it works with once, in Start, and keeps the references.

public sealed class Spinner : Component
{
    public float Speed;
    Transform transform;

    public override void Start() => transform = Owner.GetComponent<Transform>();

    public override void Update(float dt)
    {
        transform.Rotation += Speed * dt;
        if (transform.Rotation >= MathF.Tau) transform.Rotation -= MathF.Tau;
    }
}

// Chases the player when it is close enough, up to a top speed.
public sealed class Seeker : Component
{
    public float Acceleration, MaxSpeed;
    Transform transform;
    Velocity velocity;
    World world;

    public override void Start()
    {
        transform = Owner.GetComponent<Transform>();
        velocity = Owner.GetComponent<Velocity>();
        world = Owner.World;
    }

    public override void Update(float dt)
    {
        float dx = world.PlayerX - transform.X, dy = world.PlayerY - transform.Y;
        float distanceSquared = dx * dx + dy * dy;
        if (distanceSquared > Harness.AggroRadius * Harness.AggroRadius)
        {
            // Too far away: lose interest and slow down.
            velocity.X *= Harness.Friction;
            velocity.Y *= Harness.Friction;
            return;
        }
        float distance = MathF.Sqrt(distanceSquared);
        if (distance > 1f)
        {
            velocity.X += dx / distance * Acceleration * dt;
            velocity.Y += dy / distance * Acceleration * dt;
        }
        float speed = MathF.Sqrt(velocity.X * velocity.X + velocity.Y * velocity.Y);
        if (speed > MaxSpeed)
        {
            float scale = MaxSpeed / speed;
            velocity.X *= scale;
            velocity.Y *= scale;
        }
    }
}

// Moves by the velocity and bounces off the edges of the world.
public sealed class Mover : Component
{
    Transform transform;
    Velocity velocity;

    public override void Start()
    {
        transform = Owner.GetComponent<Transform>();
        velocity = Owner.GetComponent<Velocity>();
    }

    public override void Update(float dt)
    {
        transform.X += velocity.X * dt;
        transform.Y += velocity.Y * dt;
        if (transform.X < 0) { transform.X = -transform.X; velocity.X = -velocity.X; }
        else if (transform.X > Harness.WorldSize) { transform.X = 2 * Harness.WorldSize - transform.X; velocity.X = -velocity.X; }
        if (transform.Y < 0) { transform.Y = -transform.Y; velocity.Y = -velocity.Y; }
        else if (transform.Y > Harness.WorldSize) { transform.Y = 2 * Harness.WorldSize - transform.Y; velocity.Y = -velocity.Y; }
    }
}

public sealed class LavaDamage : Component
{
    Transform transform;
    Health health;
    LavaPool[] lava;

    public override void Start()
    {
        transform = Owner.GetComponent<Transform>();
        health = Owner.GetComponent<Health>();
        lava = Owner.World.Lava;
    }

    public override void Update(float dt)
    {
        foreach (var pool in lava)
        {
            float dx = transform.X - pool.X, dy = transform.Y - pool.Y;
            if (dx * dx + dy * dy < pool.Radius * pool.Radius)
            {
                health.TakeDamage(Harness.LavaDps * dt);
                return;
            }
        }
    }
}

public sealed class Regeneration : Component
{
    public float PerSecond;
    Health health;

    public override void Start() => health = Owner.GetComponent<Health>();

    public override void Update(float dt)
    {
        health.Current = MathF.Min(health.Max, health.Current + PerSecond * dt);
    }
}

public static class Game
{
    // Prefabs: the component list of each kind of object, in update order.
    static void Build(World world, Placement p)
    {
        var o = world.Spawn();
        o.AddComponent(new Transform { X = p.X, Y = p.Y });
        o.AddComponent(new MeshRenderer { Mesh = p.Mesh });
        switch (p.Prefab)
        {
            case Prefab.Rock:
                o.AddComponent(new ShadowCaster { Size = 30 });
                o.AddComponent(new Collider { Radius = 20 });
                break;
            case Prefab.Windmill:
                o.AddComponent(new ShadowCaster { Size = 40 });
                o.AddComponent(new AudioSource { Clip = 1, Volume = 0.3f });
                o.AddComponent(new Spinner { Speed = p.SpinSpeed });
                break;
            case Prefab.Coin:
                o.AddComponent(new Collider { Radius = 8 });
                o.AddComponent(new Spinner { Speed = p.SpinSpeed });
                break;
            case Prefab.Bird:
                o.AddComponent(new ShadowCaster { Size = 6 });
                o.AddComponent(new AudioSource { Clip = 2, Volume = 0.5f });
                o.AddComponent(new Velocity { X = p.VelocityX, Y = p.VelocityY });
                o.AddComponent(new Mover());
                break;
            case Prefab.Slime:
                o.AddComponent(new ShadowCaster { Size = 20 });
                o.AddComponent(new AudioSource { Clip = 3, Volume = 1f });
                o.AddComponent(new Collider { Radius = 16 });
                o.AddComponent(new Velocity());
                o.AddComponent(new Health { Current = p.MaxHealth, Max = p.MaxHealth });
                o.AddComponent(new SpawnPoint { X = p.X, Y = p.Y });
                o.AddComponent(new Seeker { Acceleration = p.Acceleration, MaxSpeed = p.MaxSpeed });
                o.AddComponent(new Mover());
                o.AddComponent(new LavaDamage());
                o.AddComponent(new Regeneration { PerSecond = Harness.RegenPerSecond });
                break;
        }
        o.Start(); // every component is in place: let them find each other
    }

    public static Report Run(Scene scene)
    {
        var world = new World { Lava = scene.Lava };
        foreach (var placement in scene.Placements)
            Build(world, placement);

        var report = new Report { Entities = world.Objects.Count };
        for (int frame = 0; frame < Harness.Frames; frame++)
        {
            Harness.PlayerPosition(frame, out world.PlayerX, out world.PlayerY);
            foreach (var gameObject in world.Objects)
                gameObject.Update(Harness.Dt);

            if (frame % Harness.SampleEvery == Harness.SampleEvery - 1)
                foreach (var gameObject in world.Objects)
                {
                    var t = gameObject.GetComponent<Transform>();
                    report.Checksum += (long)MathF.Round(t.X) + 3 * (long)MathF.Round(t.Y) + (long)MathF.Round(t.Rotation * 100f);
                    var health = gameObject.GetComponent<Health>();
                    if (health != null) report.Checksum += (long)MathF.Round(health.Current * 10f);
                }
        }
        report.Deaths = world.Deaths;
        return report;
    }
}
