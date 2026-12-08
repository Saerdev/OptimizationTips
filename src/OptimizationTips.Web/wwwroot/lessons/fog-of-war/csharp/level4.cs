public static class Solution
{
    public static List<TickStats> Simulate(GameMap map)
    {
        var fog = new Fog(map.Width, map.Height);

        // A circle is one run of tiles per row. For each radius, store how far each row
        // reaches left and right of the centre: halfWidths[dy + r].
        var circles = new Dictionary<int, int[]>();
        int count = map.Units.Count;
        var xs = new int[count];
        var ys = new int[count];
        var sight = new int[count][];
        for (int i = 0; i < count; i++)
        {
            var unit = map.Units[i];
            xs[i] = unit.X;
            ys[i] = unit.Y;
            if (!circles.TryGetValue(unit.Sight, out var halfWidths))
            {
                halfWidths = HalfWidths(unit.Sight);
                circles.Add(unit.Sight, halfWidths);
            }
            sight[i] = halfWidths;
        }

        var stats = new List<TickStats>(map.Ticks.Length);
        for (int t = 0; t < map.Ticks.Length; t++)
        {
            fog.NewlyExplored = 0;

            if (t == 0)
            {
                for (int i = 0; i < count; i++)
                    fog.Show(xs[i], ys[i], sight[i]);
            }

            foreach (var move in CollectionsMarshal.AsSpan(map.Ticks[t]))
            {
                int i = move.Unit;
                fog.Hide(xs[i], ys[i], sight[i]);
                xs[i] = move.X;
                ys[i] = move.Y;
                fog.Show(xs[i], ys[i], sight[i]);
            }

            stats.Add(new TickStats(fog.Visible, fog.NewlyExplored, fog.Checksum));
        }

        return stats;
    }

    // For each row dy = -r..r, the largest dx with dx² + dy² <= r².
    static int[] HalfWidths(int r)
    {
        var halfWidths = new int[2 * r + 1];
        for (int dy = -r; dy <= r; dy++)
        {
            int dx = 0;
            while ((dx + 1) * (dx + 1) + dy * dy <= r * r) dx++;
            halfWidths[dy + r] = dx;
        }
        return halfWidths;
    }

    sealed class Fog(int width, int height)
    {
        readonly int[] seenBy = new int[width * height];
        readonly bool[] explored = new bool[width * height];

        public int Visible;
        public long Checksum;
        public int NewlyExplored;

        public void Show(int x, int y, int[] halfWidths)
        {
            int r = halfWidths.Length / 2;
            // Clip the rows and each row's run to the map once, so the inner loop has no edge checks.
            for (int ty = Math.Max(y - r, 0); ty <= Math.Min(y + r, height - 1); ty++)
            {
                int half = halfWidths[ty - y + r];
                int row = ty * width;
                int start = row + Math.Max(x - half, 0), end = row + Math.Min(x + half, width - 1);
                for (int tile = start; tile <= end; tile++)
                {
                    if (seenBy[tile]++ != 0) continue;
                    Visible++;
                    Checksum += tile;
                    if (!explored[tile])
                    {
                        explored[tile] = true;
                        NewlyExplored++;
                    }
                }
            }
        }

        public void Hide(int x, int y, int[] halfWidths)
        {
            int r = halfWidths.Length / 2;
            for (int ty = Math.Max(y - r, 0); ty <= Math.Min(y + r, height - 1); ty++)
            {
                int half = halfWidths[ty - y + r];
                int row = ty * width;
                int start = row + Math.Max(x - half, 0), end = row + Math.Min(x + half, width - 1);
                for (int tile = start; tile <= end; tile++)
                {
                    if (--seenBy[tile] != 0) continue;
                    Visible--;
                    Checksum -= tile;
                }
            }
        }
    }
}
