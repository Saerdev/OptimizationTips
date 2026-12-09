// The harness builds the match and owns the renderer. It's identical for the starting code and
// the reference, so the timings compare like with like. Setup is not timed; Execute is.

// A 2D point or direction in pixels: plain fields and only the operations the game needs.
public struct Vec2 : IEquatable<Vec2>
{
    public float X, Y;

    public Vec2(float x, float y) { X = x; Y = y; }

    public static Vec2 Zero => default;

    public static Vec2 operator +(Vec2 a, Vec2 b) => new(a.X + b.X, a.Y + b.Y);
    public static Vec2 operator -(Vec2 a, Vec2 b) => new(a.X - b.X, a.Y - b.Y);
    public static Vec2 operator *(Vec2 v, float s) => new(v.X * s, v.Y * s);
    public static Vec2 operator /(Vec2 v, float s) => new(v.X / s, v.Y / s);
    public static bool operator ==(Vec2 a, Vec2 b) => a.X == b.X && a.Y == b.Y;
    public static bool operator !=(Vec2 a, Vec2 b) => !(a == b);

    public readonly float LengthSquared() => X * X + Y * Y;
    public readonly float Length() => MathF.Sqrt(X * X + Y * Y);

    public static float DistanceSquared(Vec2 a, Vec2 b)
    {
        float dx = a.X - b.X, dy = a.Y - b.Y;
        return dx * dx + dy * dy;
    }

    public static Vec2 Normalize(Vec2 v) => v / v.Length();

    public static Vec2 Clamp(Vec2 v, Vec2 min, Vec2 max) =>
        new(MathF.Min(MathF.Max(v.X, min.X), max.X), MathF.Min(MathF.Max(v.Y, min.Y), max.Y));

    public readonly bool Equals(Vec2 other) => this == other;
    public override readonly bool Equals(object obj) => obj is Vec2 other && this == other;
    public override readonly int GetHashCode() => HashCode.Combine(X, Y);
}

public enum EnemyKind { Grunt, Runner, Brute }

// One enemy entering the arena at the start of a frame.
public readonly record struct Spawn(EnemyKind Kind, Vec2 Position);

public sealed class Scenario
{
    public Spawn[][] SpawnsByFrame { get; init; }  // who enters at the start of each frame
    public Vec2[] PlayerPath { get; init; }     // where the player is on each frame (a recorded run)
    public Vec2[] Turrets { get; init; }        // the player's four auto-turrets
}

// What reaches the screen. The GPU clips anything outside the camera's view, so only on-screen
// sprites count. Units (layer 1) are alpha-blended and must arrive sorted by their feet (y), then
// by id; bullets (2) and particles (3) are additive, so their order doesn't matter.
public sealed class Renderer
{
    public const int Units = 1, Bullets = 2, Particles = 3;
    public const float ViewHalfWidth = 640 + 32, ViewHalfHeight = 360 + 32; // 1280 × 720, plus sprite size

    public Vec2 Camera;
    public long Drawn;
    public uint UnitOrderHash = 2166136261;
    public long AdditiveSum;

    public void Draw(int layer, int id, float x, float y)
    {
        if (MathF.Abs(x - Camera.X) > ViewHalfWidth || MathF.Abs(y - Camera.Y) > ViewHalfHeight) return;
        Drawn++;
        if (layer == Units)
            UnitOrderHash = (UnitOrderHash ^ (uint)id ^ (uint)(int)y << 16) * 16777619;
        else
            AdditiveSum += layer * 1_000_003L + id * 31L + (int)x + (int)y * 7L;
    }
}

public sealed record MatchReport(
    int Frames, int Spawned, int Kills, int Hits, int AliveAtEnd, int PlayerDamage, long Score,
    int ParticlesSpawned, long Drawn, uint UnitOrderHash, long AdditiveSum, uint HudHash, uint LogHash);

public static class Harness
{
    public const int Frames = 120;               // two seconds at 60 frames per second
    public const int WaveInterval = 40;          // a new wave every 40 frames: three waves in a match
    public const float ArenaSize = 3000;
    public const float PlayerRadius = 14;
    public const int LogLines = 200;              // the combat log keeps the last 200 lines

    // size = enemies in the first wave. Every WaveInterval frames after that, another wave of size / 2
    // pours in from just outside the screen.
    public static Scenario Setup(int size)
    {
        var random = new Random(42);
        var spawns = new List<Spawn>[Frames];
        for (int f = 0; f < Frames; f++) spawns[f] = new List<Spawn>();

        void Wave(int frame, int count)
        {
            for (int i = 0; i < count; i++)
            {
                int roll = random.Next(10);
                var kind = roll < 6 ? EnemyKind.Grunt : roll < 9 ? EnemyKind.Runner : EnemyKind.Brute;
                // Enemies come in from just off screen; the first wave is already closing in.
                float angle = random.NextSingle() * MathF.Tau;
                float distance = frame == 0 ? 350 + random.NextSingle() * 550 : 750 + random.NextSingle() * 200;
                var position = new Vec2(ArenaSize / 2, ArenaSize / 2) + new Vec2(MathF.Cos(angle), MathF.Sin(angle)) * distance;
                // A wave trickles in over half a second rather than all on one frame.
                spawns[frame + i % 30].Add(new Spawn(kind, position));
            }
        }

        Wave(0, size);
        for (int w = 1; w < Frames / WaveInterval; w++) Wave(w * WaveInterval, size / 2);

        var center = new Vec2(ArenaSize / 2, ArenaSize / 2);
        var path = new Vec2[Frames];
        for (int f = 0; f < Frames; f++)
        {
            float t = f / 60f;
            path[f] = center + new Vec2(MathF.Cos(t * 0.8f), MathF.Sin(t * 0.8f)) * 160;
        }

        var turrets = new[]
        {
            center + new Vec2(-320, -320), center + new Vec2(320, -320),
            center + new Vec2(-320, 320), center + new Vec2(320, 320),
        };

        return new Scenario
        {
            SpawnsByFrame = spawns.Select(s => s.ToArray()).ToArray(),
            PlayerPath = path,
            Turrets = turrets,
        };
    }

    public static MatchReport Execute(Scenario scenario) => Solution.Run(scenario, new Renderer());

    public static string Describe(MatchReport r) =>
        $"{r.Frames} frames: {r.Spawned} enemies spawned, {r.Kills} killed, {r.AliveAtEnd} alive at the end; " +
        $"{r.Hits} hits, score {r.Score}, player took {r.PlayerDamage} damage; {r.ParticlesSpawned} particles; " +
        $"{r.Drawn} sprites drawn, unit order {r.UnitOrderHash:X8}, additive {r.AdditiveSum}; " +
        $"HUD {r.HudHash:X8}, log {r.LogHash:X8}";

    // ---- Shared helpers, so both versions make the same "random" choices ----

    // A repeatable angle in [0, 2π) for particle k of hit number `hit`.
    public static float SparkAngle(int hit, int k)
    {
        uint h = (uint)hit * 0x9E3779B1u ^ (uint)k * 0x85EBCA77u;
        h ^= h >> 15; h *= 0x2C1B3C6Du; h ^= h >> 12;
        return (h & 0xFFFF) / 65536f * MathF.Tau;
    }

    // FNV-1a over a string's characters: how the HUD text and the combat log are checked.
    public static uint HashText(uint h, string text)
    {
        foreach (char c in text) h = (h ^ c) * 16777619;
        return h;
    }
}
