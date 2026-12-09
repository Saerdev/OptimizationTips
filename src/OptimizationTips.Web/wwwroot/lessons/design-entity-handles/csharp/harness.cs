// The harness builds the battle and calls Simulation.Run. It's identical for every level,
// so the timings compare like with like. Setup is not timed; Execute is.

// A plain 2D vector: two floats and the few operations the game needs.
public struct Vec2
{
    public float X, Y;

    public Vec2(float x, float y) { X = x; Y = y; }

    public static Vec2 operator +(Vec2 a, Vec2 b) => new(a.X + b.X, a.Y + b.Y);
    public static Vec2 operator -(Vec2 a, Vec2 b) => new(a.X - b.X, a.Y - b.Y);
    public static Vec2 operator *(Vec2 v, float s) => new(v.X * s, v.Y * s);

    public readonly float LengthSquared() => X * X + Y * Y;
}

// One enemy entering the map: on which frame, where, how fast it walks (px per frame) and how tough it is.
// Enemies march in squads: Leader is the spawn index of the squad's leader (always spawned just before
// its followers), or -1 for a leader.
public readonly record struct EnemySpawn(int Frame, float X, float Y, float Speed, int Health, int Leader);

// Where a turret stands. Turrets never move.
public readonly record struct TurretSpot(float X, float Y);

public sealed class Scenario
{
    public EnemySpawn[] Spawns { get; init; }      // sorted by Frame
    public TurretSpot[] Turrets { get; init; }
    public int ExpectedEnemies { get; init; }      // how many are on the map in a busy moment
}

public sealed class BattleReport
{
    public int Spawned { get; set; }
    public int Killed { get; set; }
    public int ReachedBase { get; set; }
    public int ShotsFired { get; set; }
    public int Hits { get; set; }
    public int Fizzled { get; set; }   // projectiles whose target was gone before they arrived
    public int Alive { get; set; }
    public long Checksum { get; set; } // Harness.Fingerprint summed over the enemies alive at the end
}

public static class Harness
{
    // The game rules. Every level plays exactly the same battle.
    public const int Frames = 300;               // 5 seconds at 60 frames per second
    public const float BaseY = 0f;               // enemies walk down (-y); reaching y <= 0 means they got through
    public const int SquadSize = 8;              // a leader and 7 followers, who keep the leader's pace while it lives
    public const float Range = 220f;             // a turret only targets enemies this close
    public const float ProjectileSpeed = 4f;     // px per frame; homing projectiles follow their target
    public const int Damage = 5;
    public const int CooldownFrames = 2;         // a turret fires at most every other frame
    public const int ScanEvery = 30;             // an idle turret's radar sweeps twice a second (staggered)

    // size = enemies on the map at the start. Reinforcement squads keep arriving at the top.
    public static Scenario Setup(int size)
    {
        var random = new Random(42);

        var turrets = new TurretSpot[Math.Max(1, size / 4)];
        for (int i = 0; i < turrets.Length; i++)
            turrets[i] = new TurretSpot(50f + random.NextSingle() * 1100f, 100f + random.NextSingle() * 300f);

        var spawns = new List<EnemySpawn>();
        for (int i = 0; i < size / SquadSize; i++)
            AddSquad(spawns, random, 0, 150f + random.NextSingle() * 750f);
        int squadsPerWave = Math.Max(1, size / 60);
        for (int frame = SquadSize; frame < Frames; frame += SquadSize)
            for (int i = 0; i < squadsPerWave; i++)
                AddSquad(spawns, random, frame, 900f + random.NextSingle() * 100f);

        return new Scenario { Spawns = spawns.ToArray(), Turrets = turrets, ExpectedEnemies = size * 2 };
    }

    static void AddSquad(List<EnemySpawn> spawns, Random random, int frame, float y)
    {
        float x = 40f + random.NextSingle() * 1120f;
        int leader = spawns.Count;
        for (int i = 0; i < SquadSize; i++)
            spawns.Add(new EnemySpawn(
                frame,
                x + random.NextSingle() * 80f - 40f,
                y + random.NextSingle() * 60f,
                1.5f + random.NextSingle() * 1.5f,
                random.Next(20, 81),
                i == 0 ? -1 : leader));
    }

    // One number per surviving enemy; summed, so the order enemies are stored in doesn't matter.
    public static long Fingerprint(int id, Vec2 position) =>
        id * 1_000_003L + 31L * (long)MathF.Round(position.X) + (long)MathF.Round(position.Y);

    public static BattleReport Execute(Scenario scenario) => Simulation.Run(scenario);

    public static string Describe(BattleReport r) =>
        $"{Frames} frames: {r.Spawned} spawned, {r.Killed} killed, {r.ReachedBase} reached the base, {r.Alive} alive; " +
        $"{r.ShotsFired} shots, {r.Hits} hits, {r.Fizzled} fizzled; checksum {r.Checksum}";
}
