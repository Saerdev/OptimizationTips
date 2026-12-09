// The harness builds the skirmish and runs the game. It's identical for every level, so the
// timings compare like with like. Setup is not timed; Execute is.

// A plain 2D vector: two floats and the operations the game needs. The operators fill in the
// fields directly rather than calling the constructor: one call per operation, not two, which
// matters in the browser's interpreter.
public struct Vec2
{
    public float X, Y;

    public Vec2(float x, float y) { X = x; Y = y; }
    public Vec2(float both) { X = both; Y = both; }

    public static readonly Vec2 Zero = default;

    public static Vec2 operator +(Vec2 a, Vec2 b) => new() { X = a.X + b.X, Y = a.Y + b.Y };
    public static Vec2 operator -(Vec2 a, Vec2 b) => new() { X = a.X - b.X, Y = a.Y - b.Y };
    public static Vec2 operator *(Vec2 v, float s) => new() { X = v.X * s, Y = v.Y * s };
    public static Vec2 operator /(Vec2 v, float s) => new() { X = v.X / s, Y = v.Y / s };

    public readonly float LengthSquared() => X * X + Y * Y;
    public readonly float Length() => MathF.Sqrt(X * X + Y * Y);

    public static float DistanceSquared(Vec2 a, Vec2 b)
    {
        float dx = a.X - b.X, dy = a.Y - b.Y;
        return dx * dx + dy * dy;
    }

    public static Vec2 Clamp(Vec2 v, Vec2 min, Vec2 max) => new()
    {
        X = v.X < min.X ? min.X : v.X > max.X ? max.X : v.X,
        Y = v.Y < min.Y ? min.Y : v.Y > max.Y ? max.Y : v.Y,
    };
}

public readonly record struct AgentSpawn(Vec2 Position, int Team, float MaxSpeed);

// One sprite for the renderer. Layers: 0 shadows, 1 bodies, 2 health bars, 3 target lines.
public readonly record struct DrawCommand(int Layer, int Sprite, Vec2 Position, int Tint);

public sealed class Scenario
{
    public float ArenaSize { get; init; }
    public AgentSpawn[] Agents { get; init; }
}

public sealed record FrameReport(int Agents, int Frames, int Kills, long DrawCommands, uint DrawChecksum, long PositionChecksum);

public static class Harness
{
    public const int Frames = 60;                 // one second at 60 frames per second
    public const float SightRadius = 96;          // AI: who can I see?
    public const float SeparationRadius = 20;     // steering: who am I about to bump into?
    public const float SeparationStrength = 8;
    public const float FlockRadius = 48;          // steering: which allies do I keep together with?
    public const float FlockWeight = 0.3f;
    public const float ContactRadius = 10;        // physics: who am I touching?
    public const float MaxSpeedLimit = 2.5f;      // no agent moves more than this per frame
    public const int MaxHealth = 30;

    // size = number of agents. Two armies start on opposite sides, already clashing in the middle.
    public static Scenario Setup(int size)
    {
        var random = new Random(42);
        float arena = MathF.Round(MathF.Sqrt(size) * 140);
        var agents = new AgentSpawn[size];
        for (int i = 0; i < size; i++)
        {
            int team = i % 2;
            float x = team == 0 ? arena * (0.05f + 0.6f * random.NextSingle()) : arena * (0.35f + 0.6f * random.NextSingle());
            float y = random.NextSingle() * arena;
            agents[i] = new AgentSpawn(new Vec2(x, y), team, 1.2f + random.NextSingle() * 1.3f);
        }
        return new Scenario { ArenaSize = arena, Agents = agents };
    }

    public static FrameReport Execute(Scenario scenario)
    {
        int gen0 = GC.CollectionCount(0), gen1 = GC.CollectionCount(1), gen2 = GC.CollectionCount(2);
        long allocated = GC.GetAllocatedBytesForCurrentThread();

        var report = Game.Run(scenario);

        allocated = GC.GetAllocatedBytesForCurrentThread() - allocated;
        Console.WriteLine($"Allocated during the run: {allocated / (1024.0 * 1024.0):F1} MB " +
                          $"({allocated / Frames / 1024.0:F0} KB per frame)");
        Console.WriteLine($"Garbage collections: gen 0: {GC.CollectionCount(0) - gen0}, " +
                          $"gen 1: {GC.CollectionCount(1) - gen1}, gen 2: {GC.CollectionCount(2) - gen2}");
        return report;
    }

    public static string Describe(FrameReport r) =>
        $"{r.Agents} agents, {r.Frames} frames: {r.Kills} kills, {r.DrawCommands} draw commands, " +
        $"draw checksum {r.DrawChecksum:X8}, position checksum {r.PositionChecksum}";

    // ---- Shared by every level, so they all make the same "random" choices ----

    // A repeatable value in [-1, 1] for this frame and agent (wander jitter).
    public static float Noise(int frame, int id, int channel)
    {
        uint h = (uint)frame * 0x9E3779B1u ^ (uint)id * 0x85EBCA77u ^ (uint)channel * 0xC2B2AE3Du;
        h ^= h >> 15; h *= 0x2C1B3C6Du; h ^= h >> 12; h *= 0x297A2D39u; h ^= h >> 15;
        return (h & 0xFFFF) / 32767.5f - 1f;
    }

    // Where a defeated agent comes back: its team's edge of the arena.
    public static Vec2 RespawnPoint(int team, int frame, int id, float arena)
    {
        float y = (Noise(frame, id, 7) + 1) * 0.5f * (arena - 1);
        return new Vec2(team == 0 ? 8 : arena - 8, y);
    }

    // The renderer's view of a frame: commands are hashed in submission order.
    public static uint Hash(uint h, in DrawCommand c)
    {
        uint packed = (uint)(c.Layer | c.Sprite << 4 | c.Tint << 8) ^ (uint)(int)(c.Position.X * 4) << 12 ^ (uint)(int)(c.Position.Y * 4) << 22;
        return (h ^ packed) * 16777619;
    }
}
