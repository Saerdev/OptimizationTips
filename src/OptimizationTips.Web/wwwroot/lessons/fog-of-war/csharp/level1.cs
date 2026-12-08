public static class Solution
{
    public static List<TickStats> Simulate(GameMap map)
    {
        var units = map.Units.ToList(); // our own copy: we move units around
        var explored = new bool[map.Width, map.Height];
        var stats = new List<TickStats>();

        foreach (var moves in map.Ticks)
        {
            foreach (var move in moves)
                units[move.Unit] = units[move.Unit] with { X = move.X, Y = move.Y };

            var visible = ComputeVisibility(map, units);

            int visibleCount = 0, newlyExplored = 0;
            long checksum = 0;
            for (int y = 0; y < map.Height; y++)
            {
                for (int x = 0; x < map.Width; x++)
                {
                    if (!visible[x, y]) continue;
                    visibleCount++;
                    checksum += y * map.Width + x;
                    if (!explored[x, y])
                    {
                        explored[x, y] = true;
                        newlyExplored++;
                    }
                }
            }
            stats.Add(new TickStats(visibleCount, newlyExplored, checksum));
        }

        return stats;
    }

    // A tile is visible if it's within sight of any of our units.
    static bool[,] ComputeVisibility(GameMap map, List<Unit> units)
    {
        var visible = new bool[map.Width, map.Height];
        for (int y = 0; y < map.Height; y++)
        {
            for (int x = 0; x < map.Width; x++)
            {
                visible[x, y] = units.Any(u => Distance(u.X, u.Y, x, y) <= u.Sight);
            }
        }
        return visible;
    }

    static double Distance(int x1, int y1, int x2, int y2)
    {
        int dx = x2 - x1, dy = y2 - y1;
        return Math.Sqrt(dx * dx + dy * dy);
    }
}
