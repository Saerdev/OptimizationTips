// Systems: each one loops over the tables that match its query. Inside a table every row
// matches, so the inner loops have no "does this entity have it?" test at all, and they walk
// packed columns from start to end.

public static class Systems
{
    public static void Spin(World world, float dt)
    {
        foreach (var table in world.Query(Components.Transform | Components.Spinner))
        {
            var transforms = table.Transforms.AsSpan(0, table.Count);
            var spinners = table.Spinners.AsSpan(0, table.Count);
            for (int i = 0; i < transforms.Length; i++)
            {
                ref var transform = ref transforms[i];
                transform.Rotation += spinners[i].Speed * dt;
                if (transform.Rotation >= MathF.Tau) transform.Rotation -= MathF.Tau;
            }
        }
    }

    public static void Seek(World world, float dt)
    {
        foreach (var table in world.Query(Components.Transform | Components.Velocity | Components.Seeker))
        {
            var transforms = table.Transforms.AsSpan(0, table.Count);
            var velocities = table.Velocities.AsSpan(0, table.Count);
            var seekers = table.Seekers.AsSpan(0, table.Count);
            for (int i = 0; i < transforms.Length; i++)
            {
                ref var transform = ref transforms[i];
                ref var velocity = ref velocities[i];
                ref var seeker = ref seekers[i];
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
    }

    public static void Move(World world, float dt)
    {
        foreach (var table in world.Query(Components.Transform | Components.Velocity | Components.Mover))
        {
            var transforms = table.Transforms.AsSpan(0, table.Count);
            var velocities = table.Velocities.AsSpan(0, table.Count);
            for (int i = 0; i < transforms.Length; i++)
            {
                ref var transform = ref transforms[i];
                ref var velocity = ref velocities[i];
                transform.X += velocity.X * dt;
                transform.Y += velocity.Y * dt;
                if (transform.X < 0) { transform.X = -transform.X; velocity.X = -velocity.X; }
                else if (transform.X > Harness.WorldSize) { transform.X = 2 * Harness.WorldSize - transform.X; velocity.X = -velocity.X; }
                if (transform.Y < 0) { transform.Y = -transform.Y; velocity.Y = -velocity.Y; }
                else if (transform.Y > Harness.WorldSize) { transform.Y = 2 * Harness.WorldSize - transform.Y; velocity.Y = -velocity.Y; }
            }
        }
    }

    public static void Lava(World world, float dt)
    {
        var lava = world.Lava;
        foreach (var table in world.Query(Components.Transform | Components.Health | Components.LavaDamage))
        {
            var transforms = table.Transforms.AsSpan(0, table.Count);
            for (int i = 0; i < transforms.Length; i++)
            {
                ref var transform = ref transforms[i];
                foreach (var pool in lava)
                {
                    float dx = transform.X - pool.X, dy = transform.Y - pool.Y;
                    if (dx * dx + dy * dy < pool.Radius * pool.Radius)
                    {
                        TakeDamage(world, table, i, Harness.LavaDps * dt);
                        break;
                    }
                }
            }
        }
    }

    public static void Regenerate(World world, float dt)
    {
        foreach (var table in world.Query(Components.Health | Components.Regeneration))
        {
            var healths = table.Healths.AsSpan(0, table.Count);
            var regenerations = table.Regenerations.AsSpan(0, table.Count);
            for (int i = 0; i < healths.Length; i++)
            {
                ref var health = ref healths[i];
                health.Current = MathF.Min(health.Max, health.Current + regenerations[i].PerSecond * dt);
            }
        }
    }

    // NEW: damage over time, after lava and regeneration.
    public static void Poison(World world, float dt)
    {
        foreach (var table in world.Query(Components.Health | Components.Poisoned))
        {
            var poisons = table.Poisons.AsSpan(0, table.Count);
            for (int i = 0; i < poisons.Length; i++)
            {
                if (poisons[i].FramesLeft == 0) continue;
                TakeDamage(world, table, i, Harness.PoisonDps * dt);
                poisons[i].FramesLeft--;
            }
        }
    }

    // NEW: every slime that is still poisoned infects the never-poisoned slimes near it.
    // New infections are collected first and added after the loops: adding a component moves
    // the entity to another table, and you can't do that to a table you're iterating.
    public static void Spread(World world, int frame)
    {
        if (frame % Harness.SpreadEvery != Harness.SpreadEvery - 1) return;
        var caught = new List<int>();
        var healthy = world.Query(Components.Transform | Components.Health, excluded: Components.Poisoned);
        foreach (var sources in world.Query(Components.Transform | Components.Poisoned))
            for (int i = 0; i < sources.Count; i++)
            {
                if (sources.Poisons[i].FramesLeft == 0) continue;
                var source = sources.Transforms[i];
                foreach (var targets in healthy)
                {
                    var transforms = targets.Transforms.AsSpan(0, targets.Count);
                    for (int j = 0; j < transforms.Length; j++)
                    {
                        float dx = transforms[j].X - source.X, dy = transforms[j].Y - source.Y;
                        if (dx * dx + dy * dy < Harness.SpreadRadius * Harness.SpreadRadius)
                            caught.Add(targets.Entities[j]);
                    }
                }
            }

        foreach (int entity in caught)
            if (!world.Has(entity, Components.Poisoned)) // two sources can find the same slime
                Infect(world, entity);
    }

    public static void Infect(World world, int entity)
    {
        var (table, row) = world.AddComponent(entity, Components.Poisoned);
        table.Poisons[row].FramesLeft = Harness.PoisonFrames;
        world.Infected++;
    }

    // Burned up (or poisoned to death): count it, and respawn at full health where the level designer placed it.
    static void TakeDamage(World world, Archetype table, int row, float amount)
    {
        ref var health = ref table.Healths[row];
        health.Current -= amount;
        if (health.Current > 0) return;
        world.Deaths++;
        health.Current = health.Max;
        table.Transforms[row].X = table.SpawnPoints[row].X;
        table.Transforms[row].Y = table.SpawnPoints[row].Y;
        table.Velocities[row] = default;
    }
}

public static class Game
{
    const Components Common = Components.Transform | Components.MeshRenderer;

    // Prefabs are component sets plus their starting values. Each set becomes one archetype.
    static Components ComponentsOf(Prefab prefab) => prefab switch
    {
        Prefab.Rock => Common | Components.ShadowCaster | Components.Collider,
        Prefab.Windmill => Common | Components.ShadowCaster | Components.AudioSource | Components.Spinner,
        Prefab.Coin => Common | Components.Collider | Components.Spinner,
        Prefab.Bird => Common | Components.ShadowCaster | Components.AudioSource | Components.Velocity | Components.Mover,
        _ => Common | Components.ShadowCaster | Components.AudioSource | Components.Collider | Components.Velocity | Components.Health |
                Components.SpawnPoint | Components.Seeker | Components.Mover | Components.LavaDamage | Components.Regeneration,
    };

    static void Build(World world, Placement p)
    {
        var (table, row) = world.CreateEntity(ComponentsOf(p.Prefab));
        table.Transforms[row] = new Transform { X = p.X, Y = p.Y };
        table.Renderers[row] = new MeshRenderer { Mesh = p.Mesh };
        switch (p.Prefab)
        {
            case Prefab.Rock: table.Shadows[row].Size = 30; table.Colliders[row].Radius = 20; break;
            case Prefab.Windmill:
                table.Shadows[row].Size = 40;
                table.Audio[row] = new AudioSource { Clip = 1, Volume = 0.3f };
                table.Spinners[row].Speed = p.SpinSpeed;
                break;
            case Prefab.Coin: table.Colliders[row].Radius = 8; table.Spinners[row].Speed = p.SpinSpeed; break;
            case Prefab.Bird:
                table.Shadows[row].Size = 6;
                table.Audio[row] = new AudioSource { Clip = 2, Volume = 0.5f };
                table.Velocities[row] = new Velocity { X = p.VelocityX, Y = p.VelocityY };
                break;
            case Prefab.Slime:
                table.Shadows[row].Size = 20;
                table.Audio[row] = new AudioSource { Clip = 3, Volume = 1f };
                table.Colliders[row].Radius = 16;
                table.Healths[row] = new Health { Current = p.MaxHealth, Max = p.MaxHealth };
                table.SpawnPoints[row] = new SpawnPoint { X = p.X, Y = p.Y };
                table.Seekers[row] = new Seeker { Acceleration = p.Acceleration, MaxSpeed = p.MaxSpeed };
                table.Regenerations[row].PerSecond = Harness.RegenPerSecond;
                break;
        }
    }

    public static Report Run(Scene scene)
    {
        var world = new World { Lava = scene.Lava };

        // The level file tells us how many of each prefab there are: size every table once.
        var counts = new int[Enum.GetValues<Prefab>().Length];
        foreach (var placement in scene.Placements)
            counts[(int)placement.Prefab]++;
        for (int i = 0; i < counts.Length; i++)
            if (counts[i] > 0) world.Table(ComponentsOf((Prefab)i), counts[i]);

        foreach (var placement in scene.Placements)
            Build(world, placement);
        foreach (int entity in scene.Poisoned) // NEW: patients zero
            Systems.Infect(world, entity);

        var report = new Report { Entities = world.Locations.Count };
        for (int frame = 0; frame < Harness.Frames; frame++)
        {
            Harness.PlayerPosition(frame, out world.PlayerX, out world.PlayerY);
            Systems.Spin(world, Harness.Dt);
            Systems.Seek(world, Harness.Dt);
            Systems.Move(world, Harness.Dt);
            Systems.Lava(world, Harness.Dt);
            Systems.Regenerate(world, Harness.Dt);
            Systems.Poison(world, Harness.Dt); // NEW
            Systems.Spread(world, frame);      // NEW

            if (frame % Harness.SampleEvery == Harness.SampleEvery - 1)
                foreach (var table in world.Archetypes)
                    for (int i = 0; i < table.Count; i++)
                    {
                        ref var t = ref table.Transforms[i];
                        report.Checksum += (long)MathF.Round(t.X) + 3 * (long)MathF.Round(t.Y) + (long)MathF.Round(t.Rotation * 100f);
                        if (table.Has(Components.Health)) report.Checksum += (long)MathF.Round(table.Healths[i].Current * 10f);
                    }
        }
        report.Deaths = world.Deaths;
        report.Infected = world.Infected;
        return report;
    }
}
