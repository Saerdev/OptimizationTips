public static class Simulation
{
    public static BattleReport Run(Scenario scenario)
    {
        var world = new World(scenario.ExpectedEnemies, scenario.Turrets.Length);
        for (int i = 0; i < scenario.Turrets.Length; i++)
            world.Turrets[i].Position = new Vec2(scenario.Turrets[i].X, scenario.Turrets[i].Y);

        var report = new BattleReport();
        var spawned = new EnemyHandle[scenario.Spawns.Length];
        int nextSpawn = 0;
        for (int frame = 0; frame < Harness.Frames; frame++)
        {
            while (nextSpawn < scenario.Spawns.Length && scenario.Spawns[nextSpawn].Frame == frame)
            {
                var spawn = scenario.Spawns[nextSpawn];
                spawned[nextSpawn] = world.Enemies.Spawn(nextSpawn, spawn, spawn.Leader >= 0 ? spawned[spawn.Leader] : default);
                nextSpawn++;
                report.Spawned++;
            }

            MoveEnemies(world.Enemies, report);
            UpdateTurrets(world, report, frame);
            UpdateProjectiles(world, report);
        }

        var enemies = world.Enemies;
        report.Alive = enemies.Count;
        for (int slot = 0; slot < enemies.SlotCount; slot++)
            if (enemies.Occupied[slot])
                report.Checksum += Harness.Fingerprint(enemies.Ids[slot], enemies.Positions[slot]);
        return report;
    }

    static void MoveEnemies(EnemyPool enemies, BattleReport report)
    {
        var positions = enemies.Positions;
        var speeds = enemies.Speeds;
        var leaders = enemies.Leaders;
        var occupied = enemies.Occupied;
        for (int slot = 0; slot < enemies.SlotCount; slot++)
        {
            if (!occupied[slot]) continue;
            // Followers keep their leader's pace; once the leader is gone, each runs at its own speed.
            var leader = leaders[slot];
            positions[slot].Y -= enemies.IsAlive(leader) ? speeds[leader.Index] : speeds[slot];
        }

        // Remove the ones that got through only after everyone has moved: a follower moved after its
        // leader must still see the leader alive this frame.
        for (int slot = 0; slot < enemies.SlotCount; slot++)
        {
            if (occupied[slot] && positions[slot].Y <= Harness.BaseY)
            {
                enemies.Destroy(slot);   // O(1): nothing is searched or shifted
                report.ReachedBase++;
            }
        }
    }

    static void UpdateTurrets(World world, BattleReport report, int frame)
    {
        var enemies = world.Enemies;
        var turrets = world.Turrets;
        for (int i = 0; i < turrets.Length; i++)
        {
            ref var turret = ref turrets[i];
            if (turret.Cooldown > 0) turret.Cooldown--;

            // Let go of a target that's gone or has walked out of range.
            if (!turret.Target.IsNone &&
                (!enemies.IsAlive(turret.Target) || !InRange(turret.Position, enemies.Positions[turret.Target.Index])))
                turret.Target = default;

            // Idle turrets look for a new target when their radar sweeps past.
            if (turret.Target.IsNone && (frame + i) % Harness.ScanEvery == 0)
                turret.Target = FindNearest(enemies, turret.Position);

            if (!turret.Target.IsNone && turret.Cooldown == 0)
            {
                world.Fire(turret.Position, turret.Target);
                turret.Cooldown = Harness.CooldownFrames;
                report.ShotsFired++;
            }
        }
    }

    static void UpdateProjectiles(World world, BattleReport report)
    {
        const float step = Harness.ProjectileSpeed;
        var enemies = world.Enemies;
        var projectiles = world.Projectiles;
        int kept = 0;
        for (int i = 0; i < world.ProjectileCount; i++)
        {
            var projectile = projectiles[i];

            // A stale handle (its enemy died, maybe its slot was even reused) fails one comparison.
            if (!enemies.IsAlive(projectile.Target))
            {
                report.Fizzled++;
                continue;
            }

            int slot = projectile.Target.Index;
            var delta = enemies.Positions[slot] - projectile.Position;
            float distanceSquared = delta.LengthSquared();
            if (distanceSquared <= step * step)
            {
                report.Hits++;
                enemies.Health[slot] -= Harness.Damage;
                if (enemies.Health[slot] <= 0)
                {
                    enemies.Destroy(slot);
                    report.Killed++;
                }
                continue;
            }

            projectile.Position += delta * (step / MathF.Sqrt(distanceSquared));
            projectiles[kept++] = projectile;   // still flying: keep it, in firing order
        }
        world.ProjectileCount = kept;
    }

    static bool InRange(Vec2 from, Vec2 to) => (to - from).LengthSquared() <= Harness.Range * Harness.Range;

    // The nearest enemy in range; ties go to the enemy that spawned first.
    static EnemyHandle FindNearest(EnemyPool enemies, Vec2 from)
    {
        var positions = enemies.Positions;
        var occupied = enemies.Occupied;
        int best = -1;
        float bestDistance = Harness.Range * Harness.Range;
        for (int slot = 0; slot < enemies.SlotCount; slot++)
        {
            if (!occupied[slot]) continue;
            float d = (positions[slot] - from).LengthSquared();
            if (d < bestDistance || (d == bestDistance && (best < 0 || enemies.Ids[slot] < enemies.Ids[best])))
            {
                best = slot;
                bestDistance = d;
            }
        }
        return best < 0 ? default : enemies.HandleAt(best);
    }
}
