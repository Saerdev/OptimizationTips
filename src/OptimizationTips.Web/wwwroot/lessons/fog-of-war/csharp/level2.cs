public static class Solution
{
    public static List<TickStats> Simulate(GameMap map)
    {
        var units = map.Units.ToList(); // our own copy: we move units around
        var visible = new bool[map.Width, map.Height];
        var explored = new bool[map.Width, map.Height];
        var stats = new List<TickStats>();

        foreach (var moves in map.Ticks)
        {
            foreach (var move in moves)
                units[move.Unit] = units[move.Unit] with { X = move.X, Y = move.Y };

            ComputeVisibility(map, units, visible);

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

    // Instead of asking every tile about every unit, let every unit mark the tiles it can see.
    // A unit can only see tiles inside the square around it, so that's all we look at.
    static void ComputeVisibility(GameMap map, List<Unit> units, bool[,] visible)
    {
        Array.Clear(visible);
        foreach (var unit in units)
        {
            int r = unit.Sight, rSquared = r * r;
            int minX = Math.Max(unit.X - r, 0), maxX = Math.Min(unit.X + r, map.Width - 1);
            int minY = Math.Max(unit.Y - r, 0), maxY = Math.Min(unit.Y + r, map.Height - 1);

            for (int y = minY; y <= maxY; y++)
            {
                int dy = y - unit.Y;
                for (int x = minX; x <= maxX; x++)
                {
                    int dx = x - unit.X;
                    if (dx * dx + dy * dy <= rSquared) // same test as Distance() <= Sight, no square root
                        visible[x, y] = true;
                }
            }
        }
    }
}
