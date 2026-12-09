// The harness builds the battle and moves the units. It's identical for every level, so the
// timings compare like with like. Setup is not timed; Execute is.

public struct Unit
{
    public float X, Y; // world pixels
    public int Team;   // 0 or 1
}

// How a unit moves: it circles its post (a guard pacing, a soldier in the melee, a scout on patrol).
public readonly record struct Route(float HomeX, float HomeY, float Radius, float Speed, float Phase);

public sealed class Battle
{
    public Route[] Routes { get; init; }
    public int[] Teams { get; init; }
}

public sealed record TargetingReport(int Units, int Frames, long Engaged, int BusiestFrame, long Checksum);

public static class Harness
{
    public const float MapSize = 65536;  // a big RTS map: 2,048 tiles of 32 px on each side
    public const float AggroRadius = 400; // a unit engages the nearest enemy within this distance
    public const int Frames = 8;

    // size = number of units. 60% are locked in one big melee in the middle of the map, 20% guard
    // the two bases, 5% hold a bridge, and 15% are scouts and patrols spread over the whole map.
    public static Battle Setup(int size)
    {
        var random = new Random(42);
        var routes = new Route[size];
        var teams = new int[size];

        (float X, float Y) Around(float cx, float cy, float radius)
        {
            // Denser towards the middle, like a real crowd.
            float angle = random.NextSingle() * MathF.Tau;
            float r = radius * random.NextSingle() * random.NextSingle();
            return (cx + MathF.Cos(angle) * r, cy + MathF.Sin(angle) * r);
        }

        for (int i = 0; i < size; i++)
        {
            int team = random.Next(2);
            int role = random.Next(20);
            (float X, float Y) home;
            float orbit;
            if (role < 12) { home = Around(32768, 32768, 800); orbit = random.Next(5, 60); }               // the battle
            else if (role < 16) { home = team == 0 ? Around(9000, 9000, 2500) : Around(56000, 56000, 2500); orbit = random.Next(10, 120); } // bases
            else if (role < 17) { home = Around(20000, 40000, 500); orbit = random.Next(5, 40); }           // the bridge
            else { home = (random.NextSingle() * MapSize, random.NextSingle() * MapSize); orbit = random.Next(200, 2000); } // scouts

            float speed = (random.NextSingle() * 4 + 1) / Math.Max(orbit, 20); // 1 to 5 px per frame
            routes[i] = new Route(home.X, home.Y, orbit, random.Next(2) == 0 ? speed : -speed, random.NextSingle() * MathF.Tau);
            teams[i] = team;
        }
        return new Battle { Routes = routes, Teams = teams };
    }

    public static TargetingReport Execute(Battle battle)
    {
        int n = battle.Routes.Length;
        var units = new Unit[n];
        var targets = new int[n];
        long engaged = 0, checksum = 0;
        int busiest = 0;

        for (int frame = 0; frame < Frames; frame++)
        {
            for (int i = 0; i < n; i++)
            {
                var r = battle.Routes[i];
                float angle = r.Phase + r.Speed * frame;
                units[i] = new Unit
                {
                    X = Math.Clamp(r.HomeX + MathF.Cos(angle) * r.Radius, 0, MapSize - 1),
                    Y = Math.Clamp(r.HomeY + MathF.Sin(angle) * r.Radius, 0, MapSize - 1),
                    Team = battle.Teams[i],
                };
            }

            // targets[i] = the nearest enemy within AggroRadius of unit i (ties: the lower index),
            // or -1 if there's none.
            Solution.FindTargets(units, targets);

            int inFrame = 0;
            for (int i = 0; i < n; i++)
            {
                if (targets[i] < 0) continue;
                inFrame++;
                checksum += (long)(targets[i] + 1) * (i % 7 + 1) + frame;
            }
            engaged += inFrame;
            busiest = Math.Max(busiest, inFrame);
        }
        return new TargetingReport(n, Frames, engaged, busiest, checksum);
    }

    public static string Describe(TargetingReport r) =>
        $"{r.Units} units, {r.Frames} frames: {r.Engaged} target picks (busiest frame {r.BusiestFrame}), checksum {r.Checksum}";
}
