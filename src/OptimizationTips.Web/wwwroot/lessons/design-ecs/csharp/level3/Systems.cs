// Systems: one loop per behaviour, over every entity that has the components it needs.
// They run in the same order the components used to update in, so the results are identical.

public static class Systems
{
    public static void Spin(World world, float dt)
    {
        const Components query = Components.Transform | Components.Spinner;
        for (int e = 0; e < world.Count; e++)
        {
            if (!world.Has(e, query)) continue;
            ref var transform = ref world.Transforms[e];
            transform.Rotation += world.Spinners[e].Speed * dt;
            if (transform.Rotation >= MathF.Tau) transform.Rotation -= MathF.Tau;
        }
    }

    public static void Seek(World world, float dt)
    {
        const Components query = Components.Transform | Components.Velocity | Components.Seeker;
        for (int e = 0; e < world.Count; e++)
        {
            if (!world.Has(e, query)) continue;
            ref var transform = ref world.Transforms[e];
            ref var velocity = ref world.Velocities[e];
            ref var seeker = ref world.Seekers[e];
            float dx = world.PlayerX - transform.X, dy = world.PlayerY - transform.Y;
            float distanceSquared = dx * dx + dy * dy;
            if (distanceSquared > Harness.AggroRadius * Harness.AggroRadius)
            {
                // Too far away: lose interest and slow down.
                velocity.X *= Harness.Friction;
                velocity.Y *= Harness.Friction;
                continue;
            }
            float distance = MathF.Sqrt(distanceSquared);
            if (distance > 1f)
            {
                velocity.X += dx / distance * seeker.Acceleration * dt;
                velocity.Y += dy / distance * seeker.Acceleration * dt;
            }
            float speed = MathF.Sqrt(velocity.X * velocity.X + velocity.Y * velocity.Y);
            if (speed > seeker.MaxSpeed)
            {
                float scale = seeker.MaxSpeed / speed;
                velocity.X *= scale;
                velocity.Y *= scale;
            }
        }
    }

    public static void Move(World world, float dt)
    {
        const Components query = Components.Transform | Components.Velocity | Components.Mover;
        for (int e = 0; e < world.Count; e++)
        {
            if (!world.Has(e, query)) continue;
            ref var transform = ref world.Transforms[e];
            ref var velocity = ref world.Velocities[e];
            transform.X += velocity.X * dt;
            transform.Y += velocity.Y * dt;
            if (transform.X < 0) { transform.X = -transform.X; velocity.X = -velocity.X; }
            else if (transform.X > Harness.WorldSize) { transform.X = 2 * Harness.WorldSize - transform.X; velocity.X = -velocity.X; }
            if (transform.Y < 0) { transform.Y = -transform.Y; velocity.Y = -velocity.Y; }
            else if (transform.Y > Harness.WorldSize) { transform.Y = 2 * Harness.WorldSize - transform.Y; velocity.Y = -velocity.Y; }
        }
    }

    public static void Lava(World world, float dt)
    {
        const Components query = Components.Transform | Components.Health | Components.LavaDamage;
        for (int e = 0; e < world.Count; e++)
        {
            if (!world.Has(e, query)) continue;
            ref var transform = ref world.Transforms[e];
            foreach (var pool in world.Lava)
            {
                float dx = transform.X - pool.X, dy = transform.Y - pool.Y;
                if (dx * dx + dy * dy < pool.Radius * pool.Radius)
                {
                    TakeDamage(world, e, Harness.LavaDps * dt);
                    break;
                }
            }
        }
    }

    public static void Regenerate(World world, float dt)
    {
        const Components query = Components.Health | Components.Regeneration;
        for (int e = 0; e < world.Count; e++)
        {
            if (!world.Has(e, query)) continue;
            ref var health = ref world.Healths[e];
            health.Current = MathF.Min(health.Max, health.Current + world.Regenerations[e].PerSecond * dt);
        }
    }

    // Burned up: count it, and respawn at full health where the level designer placed it.
    static void TakeDamage(World world, int e, float amount)
    {
        ref var health = ref world.Healths[e];
        health.Current -= amount;
        if (health.Current > 0) return;
        world.Deaths++;
        health.Current = health.Max;
        world.Transforms[e].X = world.SpawnPoints[e].X;
        world.Transforms[e].Y = world.SpawnPoints[e].Y;
        world.Velocities[e] = default;
    }
}

public static class Game
{
    const Components Common = Components.Transform | Components.MeshRenderer;

    // Prefabs are now just component sets plus their starting values.
    static void Build(World world, Placement p)
    {
        int e = p.Prefab switch
        {
            Prefab.Rock => world.CreateEntity(Common | Components.ShadowCaster | Components.Collider),
            Prefab.Windmill => world.CreateEntity(Common | Components.ShadowCaster | Components.AudioSource | Components.Spinner),
            Prefab.Coin => world.CreateEntity(Common | Components.Collider | Components.Spinner),
            Prefab.Bird => world.CreateEntity(Common | Components.ShadowCaster | Components.AudioSource | Components.Velocity | Components.Mover),
            _ => world.CreateEntity(Common | Components.ShadowCaster | Components.AudioSource | Components.Collider | Components.Velocity | Components.Health |
                Components.SpawnPoint | Components.Seeker | Components.Mover | Components.LavaDamage | Components.Regeneration),
        };
        world.Transforms[e] = new Transform { X = p.X, Y = p.Y };
        world.Renderers[e] = new MeshRenderer { Mesh = p.Mesh };
        switch (p.Prefab)
        {
            case Prefab.Rock: world.Shadows[e].Size = 30; world.Colliders[e].Radius = 20; break;
            case Prefab.Windmill:
                world.Shadows[e].Size = 40;
                world.Audio[e] = new AudioSource { Clip = 1, Volume = 0.3f };
                world.Spinners[e].Speed = p.SpinSpeed;
                break;
            case Prefab.Coin: world.Colliders[e].Radius = 8; world.Spinners[e].Speed = p.SpinSpeed; break;
            case Prefab.Bird:
                world.Shadows[e].Size = 6;
                world.Audio[e] = new AudioSource { Clip = 2, Volume = 0.5f };
                world.Velocities[e] = new Velocity { X = p.VelocityX, Y = p.VelocityY };
                break;
            case Prefab.Slime:
                world.Shadows[e].Size = 20;
                world.Audio[e] = new AudioSource { Clip = 3, Volume = 1f };
                world.Colliders[e].Radius = 16;
                world.Healths[e] = new Health { Current = p.MaxHealth, Max = p.MaxHealth };
                world.SpawnPoints[e] = new SpawnPoint { X = p.X, Y = p.Y };
                world.Seekers[e] = new Seeker { Acceleration = p.Acceleration, MaxSpeed = p.MaxSpeed };
                world.Regenerations[e].PerSecond = Harness.RegenPerSecond;
                break;
        }
    }

    public static Report Run(Scene scene)
    {
        var world = new World(scene.Placements.Length) { Lava = scene.Lava };
        foreach (var placement in scene.Placements)
            Build(world, placement);

        var report = new Report { Entities = world.Count };
        for (int frame = 0; frame < Harness.Frames; frame++)
        {
            Harness.PlayerPosition(frame, out world.PlayerX, out world.PlayerY);
            Systems.Spin(world, Harness.Dt);
            Systems.Seek(world, Harness.Dt);
            Systems.Move(world, Harness.Dt);
            Systems.Lava(world, Harness.Dt);
            Systems.Regenerate(world, Harness.Dt);

            if (frame % Harness.SampleEvery == Harness.SampleEvery - 1)
                for (int e = 0; e < world.Count; e++)
                {
                    ref var t = ref world.Transforms[e];
                    report.Checksum += (long)MathF.Round(t.X) + 3 * (long)MathF.Round(t.Y) + (long)MathF.Round(t.Rotation * 100f);
                    if (world.Has(e, Components.Health)) report.Checksum += (long)MathF.Round(world.Healths[e].Current * 10f);
                }
        }
        report.Deaths = world.Deaths;
        return report;
    }
}
