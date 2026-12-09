// The harness builds the battle and calls Battle.Run. It's identical for every level, so the
// timings compare like with like. Setup is not timed; Execute is.

// One soldier at the start of the battle: which side, where, and the point it patrols towards.
public readonly record struct UnitSpawn(int Team, float X, float Y, float PatrolX, float PatrolY, int Health);

public sealed class Scenario
{
    public UnitSpawn[] Units { get; init; }
}

// What a soldier is doing this frame. The HUD colours units by it, and the report counts it.
public enum Activity { Patrol, Chase, Attack, Regroup, Flee }

// The game rules, as tuned by the designers. Every level plays by exactly these.
public static class Rules
{
    public const int Frames = 180;            // 3 seconds at 60 frames per second
    public const int PerceptionEvery = 10;    // units look around 6 times a second (reaction time)
    public const int SampleEvery = 30;        // the report counts activities every 30th frame

    public const float Width = 1000f, Height = 700f;
    public const float SightRange = 150f;     // how far a unit notices enemies and allies
    public const float CrowdRange = 100f;      // "how many are around me?" when deciding to regroup
    public const float AttackRange = 20f;     // melee reach
    public const float RegroupDistance = 25f; // close enough to the ally you're falling back to
    public const float Speed = 1.5f;          // pixels per frame
    public const float WaypointReached = 4f;

    public const int MaxHealth = 100;
    public const int FleeBelow = 30;          // health under which a unit runs from the nearest enemy
    public const int Damage = 12;
    public const int AttackCooldown = 20;     // frames between swings

    // Movement is the same arithmetic in every level, so positions match bit for bit.
    public static void MoveToward(ref float x, ref float y, float targetX, float targetY)
    {
        float dx = targetX - x, dy = targetY - y;
        float distance = MathF.Sqrt(dx * dx + dy * dy);
        if (distance <= Speed) { x = targetX; y = targetY; return; }
        x += dx / distance * Speed;
        y += dy / distance * Speed;
    }

    public static void MoveAway(ref float x, ref float y, float fromX, float fromY)
    {
        float dx = x - fromX, dy = y - fromY;
        float distance = MathF.Sqrt(dx * dx + dy * dy);
        if (distance > 0f)
        {
            x += dx / distance * Speed;
            y += dy / distance * Speed;
        }
        x = Math.Clamp(x, 0f, Width);
        y = Math.Clamp(y, 0f, Height);
    }
}

public sealed class BattleReport
{
    public List<int> ActivitySamples { get; } = new(); // 5 counts (one per Activity) every 30th frame
    public int[] AliveByTeam { get; } = new int[2];
    public long TotalHealth { get; set; }
    public int Hits { get; set; }
    public long Checksum { get; set; }                 // rounded positions of the survivors
}

public static class Harness
{
    // size = soldiers on the field, half per side. The armies start facing each other and patrol
    // towards the other side, so the fighting starts within the first second.
    public static Scenario Setup(int size)
    {
        var random = new Random(42);
        var units = new UnitSpawn[size];
        for (int i = 0; i < size; i++)
        {
            int team = i % 2;
            float x = team == 0 ? 250f + random.NextSingle() * 200f : 550f + random.NextSingle() * 200f;
            float y = 40f + random.NextSingle() * (Rules.Height - 80f);
            float patrolX = team == 0 ? 600f + random.NextSingle() * 350f : 50f + random.NextSingle() * 350f;
            float patrolY = 40f + random.NextSingle() * (Rules.Height - 80f);
            units[i] = new UnitSpawn(team, x, y, patrolX, patrolY, random.Next(45, Rules.MaxHealth + 1));
        }
        return new Scenario { Units = units };
    }

    public static BattleReport Execute(Scenario scenario) => Battle.Run(scenario);

    public static string Describe(BattleReport r) =>
        $"{Rules.Frames} frames, {r.Hits} hits, alive {r.AliveByTeam[0]} vs {r.AliveByTeam[1]}, " +
        $"health {r.TotalHealth}, patrol/chase/attack/regroup/flee every {Rules.SampleEvery} frames: " +
        $"{string.Join(" ", r.ActivitySamples.Chunk(5).Select(c => string.Join("/", c)))}, checksum {r.Checksum}";
}
