public static class Simulation
{
    public static BattleReport Run(Scenario scenario)
    {
        var world = new World();
        foreach (var spot in scenario.Turrets)
            world.Turrets.Add(new Turret { Position = new Vec2(spot.X, spot.Y) });

        var report = new BattleReport();
        var spawned = new Enemy[scenario.Spawns.Length];
        int nextSpawn = 0;
        for (int frame = 0; frame < Harness.Frames; frame++)
        {
            while (nextSpawn < scenario.Spawns.Length && scenario.Spawns[nextSpawn].Frame == frame)
            {
                var spawn = scenario.Spawns[nextSpawn];
                spawned[nextSpawn] = world.Spawn(nextSpawn, spawn, spawn.Leader >= 0 ? spawned[spawn.Leader] : null);
                nextSpawn++;
                report.Spawned++;
            }

            MoveEnemies(world, report);
            UpdateTurrets(world, report, frame);
            UpdateProjectiles(world, report);
        }

        report.Alive = world.Enemies.Count;
        foreach (var enemy in world.Enemies)
            report.Checksum += Harness.Fingerprint(enemy.Id, enemy.Position);
        return report;
    }

    static void MoveEnemies(World world, BattleReport report)
    {
        // Followers keep their leader's pace; once the leader is gone, each runs at its own speed.
        foreach (var enemy in world.Enemies)
            enemy.Position.Y -= world.IsAlive(enemy.Leader) ? enemy.Leader.Speed : enemy.Speed;

        foreach (var enemy in world.Enemies.Where(e => e.Position.Y <= Harness.BaseY).ToList())
        {
            world.Destroy(enemy);
            report.ReachedBase++;
        }
    }

    static void UpdateTurrets(World world, BattleReport report, int frame)
    {
        for (int i = 0; i < world.Turrets.Count; i++)
        {
            var turret = world.Turrets[i];
            if (turret.Cooldown > 0) turret.Cooldown--;

            // Let go of a target that's gone or has walked out of range.
            if (turret.Target != null && (!world.IsAlive(turret.Target) || !InRange(turret.Position, turret.Target.Position)))
                turret.Target = null;

            // Idle turrets look for a new target when their radar sweeps past.
            if (turret.Target == null && (frame + i) % Harness.ScanEvery == 0)
                turret.Target = FindNearest(world, turret.Position);

            if (turret.Target != null && turret.Cooldown == 0)
            {
                world.Projectiles.Add(new Projectile { Position = turret.Position, Target = turret.Target });
                turret.Cooldown = Harness.CooldownFrames;
                report.ShotsFired++;
            }
        }
    }

    static void UpdateProjectiles(World world, BattleReport report)
    {
        const float step = Harness.ProjectileSpeed;
        foreach (var projectile in world.Projectiles)
        {
            // Another projectile may have killed the target since this one was fired.
            if (!world.IsAlive(projectile.Target))
            {
                projectile.Done = true;
                report.Fizzled++;
                continue;
            }

            var target = projectile.Target;
            var delta = target.Position - projectile.Position;
            float distanceSquared = delta.LengthSquared();
            if (distanceSquared <= step * step)
            {
                projectile.Done = true;
                report.Hits++;
                target.Health -= Harness.Damage;
                if (target.Health <= 0)
                {
                    world.Destroy(target);
                    report.Killed++;
                }
            }
            else
            {
                projectile.Position += delta * (step / MathF.Sqrt(distanceSquared));
            }
        }
        world.Projectiles.RemoveAll(p => p.Done);
    }

    static bool InRange(Vec2 from, Vec2 to) => (to - from).LengthSquared() <= Harness.Range * Harness.Range;

    // The nearest enemy in range; ties go to the enemy that spawned first.
    static Enemy FindNearest(World world, Vec2 from)
    {
        Enemy best = null;
        float bestDistance = Harness.Range * Harness.Range;
        foreach (var enemy in world.Enemies)
        {
            float d = (enemy.Position - from).LengthSquared();
            if (d < bestDistance || (d == bestDistance && (best == null || enemy.Id < best.Id)))
            {
                best = enemy;
                bestDistance = d;
            }
        }
        return best;
    }
}
