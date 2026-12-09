// The harness builds the test data and calls your Solution. It's identical for every level,
// so the timings compare like with like. Setup is not timed; Execute is.

// A 2D point or direction, the kind every engine has (only what this game needs).
public struct Vec2
{
    public float X, Y;
    public Vec2(float x, float y) { X = x; Y = y; }
    public static Vec2 operator +(Vec2 a, Vec2 b) => new Vec2(a.X + b.X, a.Y + b.Y);
    public static float Distance(Vec2 a, Vec2 b)
    {
        float dx = a.X - b.X, dy = a.Y - b.Y;
        return MathF.Sqrt(dx * dx + dy * dy);
    }
}

// Everything is a circle. Positions are in pixels; the arena is Width × Height, y grows downwards.
// Positions, velocities and radii are always whole numbers (stored as floats, like any engine),
// so every level computes exactly the same distances.
public struct Bullet
{
    public int Id;          // its index in the bullets array
    public Vec2 Position;
    public Vec2 Velocity;   // pixels per frame
    public float Radius;    // 3 to 6 px
}

public struct Enemy
{
    public int Id;          // its index in the enemies array
    public Vec2 Position;
    public Vec2 Velocity;
    public float Radius;    // 12 to 30 px
    public int Health;
}

// One bullet overlapping one enemy in this frame.
public readonly record struct Hit(int Bullet, int Enemy);

// The state of the battle when the wave arrives.
public sealed record Wave(Bullet[] Bullets, Enemy[] Enemies);

public sealed record BattleReport(int Frames, int Bullets, int Enemies, int Hits, int BusiestFrame, int Kills, uint Checksum);

public static class Harness
{
    public const int Width = 2560, Height = 1440;
    public const int Frames = 60;       // one second of game time at 60 frames per second
    public const int EnemyCount = 500;  // a big wave
    public const float MaxBulletRadius = 6, MaxEnemyRadius = 30;

    // size = number of bullets on screen. Eight turrets along the bottom edge keep firing upwards;
    // a bullet that leaves the screen or hits an enemy is fired again from a turret.
    public static Wave Setup(int size)
    {
        var random = new Random(42);
        var bullets = new Bullet[size];
        for (int i = 0; i < size; i++)
        {
            bullets[i] = new Bullet
            {
                Id = i,
                Position = new Vec2(random.Next(Width), random.Next(Height)),
                Velocity = new Vec2(random.Next(-4, 5), -random.Next(6, 13)),
                Radius = random.Next(3, 7),
            };
        }

        var enemies = new Enemy[EnemyCount];
        for (int i = 0; i < enemies.Length; i++)
        {
            int radius = random.Next(12, 31);
            enemies[i] = new Enemy
            {
                Id = i,
                Position = new Vec2(random.Next(radius, Width - radius), random.Next(radius, Height - radius)),
                Velocity = new Vec2(random.Next(-2, 3), random.Next(-2, 3)),
                Radius = radius,
                Health = random.Next(10, 41),
            };
        }
        return new Wave(bullets, enemies);
    }

    public static BattleReport Execute(Wave wave)
    {
        // Work on copies, so every run starts from the same wave.
        var bullets = (Bullet[])wave.Bullets.Clone();
        var enemies = (Enemy[])wave.Enemies.Clone();
        var hits = new List<Hit>();
        var bulletHit = new bool[bullets.Length];
        var damage = new int[enemies.Length];
        int totalHits = 0, busiest = 0, kills = 0;
        uint checksum = 0;

        for (int frame = 0; frame < Frames; frame++)
        {
            Move(bullets, enemies, frame);

            hits.Clear();
            Solution.FindHits(bullets, enemies, hits);

            // Every overlapping pair counts once, in any order: the outcome doesn't depend on
            // the order the hits were found in.
            totalHits += hits.Count;
            busiest = Math.Max(busiest, hits.Count);
            foreach (var hit in hits)
            {
                bulletHit[hit.Bullet] = true;
                damage[hit.Enemy]++;
                checksum += Hash(frame, hit.Bullet, hit.Enemy);
            }

            for (int i = 0; i < bullets.Length; i++)
            {
                if (!bulletHit[i]) continue;
                bulletHit[i] = false;
                FireBullet(ref bullets[i], frame);
            }
            for (int i = 0; i < enemies.Length; i++)
            {
                if (damage[i] == 0) continue;
                enemies[i].Health -= damage[i];
                damage[i] = 0;
                if (enemies[i].Health <= 0)
                {
                    kills++;
                    SpawnEnemy(ref enemies[i], frame);
                }
            }
        }
        return new BattleReport(Frames, bullets.Length, enemies.Length, totalHits, busiest, kills, checksum);
    }

    public static string Describe(BattleReport r) =>
        $"{r.Frames} frames, {r.Bullets} bullets vs {r.Enemies} enemies: {r.Hits} hits " +
        $"(average {r.Hits / r.Frames} per frame, busiest frame {r.BusiestFrame}), {r.Kills} kills, checksum {r.Checksum:X8}";

    static void Move(Bullet[] bullets, Enemy[] enemies, int frame)
    {
        for (int i = 0; i < bullets.Length; i++)
        {
            ref var b = ref bullets[i];
            b.Position += b.Velocity;
            if (b.Position.X < 0 || b.Position.X >= Width || b.Position.Y < 0 || b.Position.Y >= Height)
                FireBullet(ref b, frame);
        }

        for (int i = 0; i < enemies.Length; i++)
        {
            ref var e = ref enemies[i];
            e.Position += e.Velocity;
            // Bounce off the walls.
            if (e.Position.X < e.Radius || e.Position.X > Width - e.Radius)
            {
                e.Velocity.X = -e.Velocity.X;
                e.Position.X = Math.Clamp(e.Position.X, e.Radius, Width - e.Radius);
            }
            if (e.Position.Y < e.Radius || e.Position.Y > Height - e.Radius)
            {
                e.Velocity.Y = -e.Velocity.Y;
                e.Position.Y = Math.Clamp(e.Position.Y, e.Radius, Height - e.Radius);
            }
        }
    }

    // The game's "random" spawn table: a hash of the frame and the entity, so runs are repeatable.
    static void FireBullet(ref Bullet b, int frame)
    {
        uint h = Hash(frame, b.Id, 1);
        int turret = (int)(h % 8);
        b.Position = new Vec2(160 + turret * 320, Height - 40);
        b.Velocity = new Vec2((int)(h / 8 % 9) - 4, -6 - (int)(h / 128 % 7));
        b.Radius = 3 + (int)(h / 1024 % 4);
    }

    static void SpawnEnemy(ref Enemy e, int frame)
    {
        uint h = Hash(frame, e.Id, 2);
        int radius = 12 + (int)(h % 19);
        e.Radius = radius;
        e.Position = new Vec2(radius + (int)(h / 32 % 2048), radius);
        e.Velocity = new Vec2((int)(h / 65536 % 5) - 2, 1 + (int)(h / 524288 % 2));
        e.Health = 10 + (int)(h / 1048576 % 31);
    }

    static uint Hash(int a, int b, int c)
    {
        uint h = (uint)a * 0x9E3779B1u ^ (uint)b * 0x85EBCA77u ^ (uint)c * 0xC2B2AE3Du;
        h ^= h >> 16;
        h *= 0x7FEB352Du;
        h ^= h >> 15;
        h *= 0x846CA68Bu;
        h ^= h >> 16;
        return h;
    }
}
