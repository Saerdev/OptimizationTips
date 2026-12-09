// The harness builds the test data and calls your Solution. It's identical for every level,
// so the timings compare like with like. Setup is not timed; Execute is.

// A 2D point or direction, in pixels: the small vector type every game codebase has.
// Just the operators the game code uses.
public struct Vec2
{
    public float X, Y;

    public Vec2(float x, float y) { X = x; Y = y; }

    public static Vec2 operator +(Vec2 a, Vec2 b) => new(a.X + b.X, a.Y + b.Y);
    public static Vec2 operator *(Vec2 v, float s) => new(v.X * s, v.Y * s);
}

// One particle to create: where, how fast, and for how many frames it lives.
public readonly record struct Spawn(float X, float Y, float VelocityX, float VelocityY, int Life);

public sealed class Scenario
{
    // SpawnsByFrame[f] = the particles the emitters create at the start of frame f.
    public Spawn[][] SpawnsByFrame { get; init; }

    // The pool size the effects artist signed off on: more than the scene ever has alive at once.
    public int MaxParticles { get; init; }
}

public sealed class SimulationStats
{
    public List<int> AliveSamples { get; } = new(); // alive count every 30th frame
    public long Spawned { get; set; }
    public int PeakAlive { get; set; }
    public long Checksum { get; set; }              // sum of rounded positions every 30th frame
}

public static class Harness
{
    public const int Frames = 300;          // 5 seconds at 60 frames per second
    public const int SampleEvery = 30;      // record stats on frames 29, 59, 89, ...
    public const float Dt = 1f / 60f;       // seconds per frame
    public const float Gravity = 600f;      // pixels per second², pointing down (+y)
    public const float Drag = 0.985f;       // velocity kept per frame (air resistance)
    public const float Ground = 700f;       // y of the floor; particles bounce off it
    public const float Bounce = 0.4f;       // speed kept after a bounce

    // size = particles alive in a quiet moment. Three emitters (sparks, smoke, embers) keep about
    // that many in the air; four big explosions each add `size` more at once.
    public static Scenario Setup(int size)
    {
        var random = new Random(42);
        var explosionFrames = new[] { 40, 110, 170, 230 };
        int perFrame = Math.Max(1, size / 60); // lifetimes average 60 frames

        var spawnsByFrame = new Spawn[Frames][];
        for (int frame = 0; frame < Frames; frame++)
        {
            var spawns = new List<Spawn>();

            for (int i = 0; i < perFrame; i++)
            {
                float emitterX = 200f + 440f * (i % 3);
                spawns.Add(new Spawn(
                    emitterX + random.NextSingle() * 20f - 10f,
                    650f + random.NextSingle() * 10f,
                    random.NextSingle() * 160f - 80f,
                    -250f - random.NextSingle() * 350f,
                    random.Next(30, 91)));
            }

            if (Array.IndexOf(explosionFrames, frame) >= 0)
            {
                float centerX = 300f + random.NextSingle() * 680f;
                float centerY = 250f + random.NextSingle() * 200f;
                for (int i = 0; i < size; i++)
                {
                    float angle = random.NextSingle() * MathF.Tau;
                    float speed = 100f + random.NextSingle() * 700f;
                    spawns.Add(new Spawn(
                        centerX, centerY,
                        MathF.Cos(angle) * speed, MathF.Sin(angle) * speed,
                        random.Next(20, 81)));
                }
            }

            spawnsByFrame[frame] = spawns.ToArray();
        }

        return new Scenario { SpawnsByFrame = spawnsByFrame, MaxParticles = size * 3 };
    }

    public static SimulationStats Execute(Scenario scenario) => Solution.Simulate(scenario);

    public static string Describe(SimulationStats stats) =>
        $"{Frames} frames, {stats.Spawned} spawned, peak {stats.PeakAlive} alive, " +
        $"alive every {SampleEvery} frames: {string.Join(" ", stats.AliveSamples)}, checksum {stats.Checksum}";
}
