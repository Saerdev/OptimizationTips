public static class Solution
{
    public static List<TickStats> Simulate(GameMap map)
    {
        var fog = new Fog(map.Width, map.Height);

        // Every unit has the same circle shape for its sight radius: work each shape out once.
        var circles = new Dictionary<int, (int Dx, int Dy)[]>();
        var xs = new int[map.Units.Count];
        var ys = new int[map.Units.Count];
        var sight = new (int Dx, int Dy)[map.Units.Count][];
        for (int i = 0; i < map.Units.Count; i++)
        {
            var unit = map.Units[i];
            xs[i] = unit.X;
            ys[i] = unit.Y;
            if (!circles.TryGetValue(unit.Sight, out var circle))
            {
                circle = Circle(unit.Sight);
                circles.Add(unit.Sight, circle);
            }
            sight[i] = circle;
        }

        var stats = new List<TickStats>(map.Ticks.Length);
        for (int t = 0; t < map.Ticks.Length; t++)
        {
            fog.NewlyExplored = 0;

            if (t == 0)
            {
                // First tick: nothing is visible yet, so every unit stamps its circle.
                for (int i = 0; i < xs.Length; i++)
                    fog.Stamp(xs[i], ys[i], sight[i], +1);
            }

            // After that, only the units that moved change anything: take their old circle
            // off the map and put the new one on. Everyone standing still is left alone.
            foreach (var move in map.Ticks[t])
            {
                int i = move.Unit;
                fog.Stamp(xs[i], ys[i], sight[i], -1);
                xs[i] = move.X;
                ys[i] = move.Y;
                fog.Stamp(xs[i], ys[i], sight[i], +1);
            }

            stats.Add(new TickStats(fog.Visible, fog.NewlyExplored, fog.Checksum));
        }

        return stats;
    }

    // Every (dx, dy) with dx² + dy² <= r²: the tiles a unit at (0, 0) can see.
    static (int Dx, int Dy)[] Circle(int r)
    {
        var offsets = new List<(int Dx, int Dy)>();
        for (int dy = -r; dy <= r; dy++)
            for (int dx = -r; dx <= r; dx++)
                if (dx * dx + dy * dy <= r * r)
                    offsets.Add((dx, dy));
        return offsets.ToArray();
    }

    sealed class Fog(int width, int height)
    {
        // How many units can see each tile (y * width + x). Visible means "more than zero".
        readonly int[] seenBy = new int[width * height];
        readonly bool[] explored = new bool[width * height];

        // Kept up to date as tiles flip between visible and hidden, so a tick never scans the map.
        public int Visible;
        public long Checksum;
        public int NewlyExplored;

        public void Stamp(int x, int y, (int Dx, int Dy)[] circle, int delta)
        {
            foreach (var (dx, dy) in circle)
            {
                int tx = x + dx, ty = y + dy;
                if ((uint)tx >= (uint)width || (uint)ty >= (uint)height) continue; // off the map

                int tile = ty * width + tx;
                int before = seenBy[tile];
                seenBy[tile] = before + delta;

                if (before == 0) // hidden -> visible
                {
                    Visible++;
                    Checksum += tile;
                    if (!explored[tile])
                    {
                        explored[tile] = true;
                        NewlyExplored++;
                    }
                }
                else if (before + delta == 0) // visible -> hidden
                {
                    Visible--;
                    Checksum -= tile;
                }
            }
        }
    }
}
