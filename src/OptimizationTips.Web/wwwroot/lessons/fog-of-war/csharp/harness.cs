// The harness builds the test data and calls your Solution. It's identical for every level,
// so the timings compare like with like. Setup is not timed; Execute is.

// One of the player's units: where it starts, and how far it can see (in tiles).
public sealed record Unit(int X, int Y, int Sight);

// An order for one tick: unit number `Unit` (its index in Units) steps to tile (X, Y).
public sealed record Move(int Unit, int X, int Y);

public sealed class GameMap
{
    public int Width { get; init; }
    public int Height { get; init; }
    public List<Unit> Units { get; init; } = new();

    // Ticks[t] = the moves to apply at the start of tick t, before working out what's visible.
    // Each unit moves at most once per tick, and only ever to a neighbouring tile.
    public List<Move>[] Ticks { get; init; } = Array.Empty<List<Move>>();
}

// What the player can see after a tick:
//   Visible       = tiles within sight of at least one unit
//   NewlyExplored = visible tiles that had never been visible before this tick
//   Checksum      = sum of (y * Width + x) over the visible tiles
public sealed record TickStats(int Visible, int NewlyExplored, long Checksum);

public static class Harness
{
    public const int MapSize = 160;   // 160 x 160 tiles
    public const int TickCount = 20;  // about a second of game time

    // size = number of units. Most of them sit around three bases; the rest are dotted about
    // the map. About one in six is on patrol and takes a step every tick; the others stand still.
    public static GameMap Setup(int size)
    {
        var random = new Random(42);
        int[][] bases = [[30, 35], [110, 50], [70, 125]];

        var units = new List<Unit>(size);
        var patrolling = new List<(int Unit, int Dx, int Dy)>();
        for (int i = 0; i < size; i++)
        {
            int x, y;
            if (random.Next(10) < 7)
            {
                var home = bases[random.Next(bases.Length)];
                x = Math.Clamp(home[0] + random.Next(-18, 19), 0, MapSize - 1);
                y = Math.Clamp(home[1] + random.Next(-18, 19), 0, MapSize - 1);
            }
            else
            {
                x = random.Next(MapSize);
                y = random.Next(MapSize);
            }

            // Ordinary units see 4 to 8 tiles; one in ten is a scout that sees 12.
            int sight = random.Next(10) == 0 ? 12 : random.Next(4, 9);
            units.Add(new Unit(x, y, sight));

            if (random.Next(6) == 0)
            {
                int dx, dy;
                do { dx = random.Next(-1, 2); dy = random.Next(-1, 2); } while (dx == 0 && dy == 0);
                patrolling.Add((i, dx, dy));
            }
        }

        // Script the patrols: one step per tick, turning back at the edge of the map.
        var xs = units.Select(u => u.X).ToArray();
        var ys = units.Select(u => u.Y).ToArray();
        var ticks = new List<Move>[TickCount];
        for (int t = 0; t < TickCount; t++)
        {
            ticks[t] = new List<Move>();
            if (t == 0) continue; // tick 0 is the starting position
            for (int p = 0; p < patrolling.Count; p++)
            {
                var (unit, dx, dy) = patrolling[p];
                if (xs[unit] + dx < 0 || xs[unit] + dx >= MapSize) dx = -dx;
                if (ys[unit] + dy < 0 || ys[unit] + dy >= MapSize) dy = -dy;
                patrolling[p] = (unit, dx, dy);
                xs[unit] += dx;
                ys[unit] += dy;
                ticks[t].Add(new Move(unit, xs[unit], ys[unit]));
            }
        }

        return new GameMap { Width = MapSize, Height = MapSize, Units = units, Ticks = ticks };
    }

    // One entry per tick.
    public static List<TickStats> Execute(GameMap map) =>
        Solution.Simulate(map);

    public static string Describe(List<TickStats> ticks)
    {
        int peak = 0, explored = 0;
        long checksum = 0;
        for (int i = 0; i < ticks.Count; i++)
        {
            var t = ticks[i];
            peak = Math.Max(peak, t.Visible);
            explored += t.NewlyExplored;
            checksum += t.Checksum * (i % 7 + 1) + t.Visible;
        }
        return $"{ticks.Count} ticks, visible at start: {ticks[0].Visible} tiles, at end: {ticks[^1].Visible}, " +
               $"peak: {peak}, explored: {explored}, checksum {checksum}";
    }
}
