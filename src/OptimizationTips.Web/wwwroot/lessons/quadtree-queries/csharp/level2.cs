public static class Solution
{
    // The textbook choice: cells as big as the query radius, so every enemy in range is in the
    // unit's own cell or one of the 8 around it.
    const float CellSize = 400;
    static readonly int Columns = (int)MathF.Ceiling(Harness.MapSize / CellSize);
    static readonly int Reach = (int)MathF.Ceiling(Harness.AggroRadius / CellSize); // cells to look at on each side

    // One grid per team, so a query only ever sees enemies. Reused every frame.
    sealed class Grid
    {
        public int[] CellStart = new int[Columns * Columns + 1];
        public float[] X = [], Y = [];
        public int[] Id = [];
    }

    static readonly Grid[] grids = [new Grid(), new Grid()];

    static int CellOf(float v) => Math.Min((int)(v / CellSize), Columns - 1);

    public static void FindTargets(Unit[] units, int[] targets)
    {
        Build(grids[0], units, 0);
        Build(grids[1], units, 1);

        const float range2 = Harness.AggroRadius * Harness.AggroRadius;
        for (int i = 0; i < units.Length; i++)
        {
            float x = units[i].X, y = units[i].Y;
            var enemies = grids[1 - units[i].Team];
            int cx = CellOf(x), cy = CellOf(y);
            int x0 = Math.Max(cx - Reach, 0), x1 = Math.Min(cx + Reach, Columns - 1);
            int y0 = Math.Max(cy - Reach, 0), y1 = Math.Min(cy + Reach, Columns - 1);

            int best = int.MaxValue;
            float bestDistance2 = range2;
            for (int row = y0; row <= y1; row++)
            {
                // The cells of one row are next to each other: one contiguous range.
                int end = enemies.CellStart[row * Columns + x1 + 1];
                for (int k = enemies.CellStart[row * Columns + x0]; k < end; k++)
                {
                    float dx = enemies.X[k] - x, dy = enemies.Y[k] - y;
                    float d2 = dx * dx + dy * dy;
                    // Cells aren't visited in index order, so ties are broken explicitly.
                    if (d2 < bestDistance2 || (d2 == bestDistance2 && enemies.Id[k] < best))
                    {
                        best = enemies.Id[k];
                        bestDistance2 = d2;
                    }
                }
            }
            targets[i] = best == int.MaxValue ? -1 : best;
        }
    }

    // A counting sort of one team's units into the cells: count, prefix-sum, place.
    static void Build(Grid grid, Unit[] units, int team)
    {
        var start = grid.CellStart;
        Array.Clear(start);
        int count = 0;
        foreach (var u in units)
        {
            if (u.Team != team) continue;
            start[CellOf(u.Y) * Columns + CellOf(u.X)]++;
            count++;
        }
        for (int c = 1; c < start.Length; c++) start[c] += start[c - 1];

        if (grid.X.Length < count)
        {
            grid.X = new float[count];
            grid.Y = new float[count];
            grid.Id = new int[count];
        }

        // Now start[c] is where cell c ends. Place each unit just before its cell's end, moving the end
        // back; when all are placed, start[c] is where cell c begins, and start[^1] is the total.
        for (int i = units.Length - 1; i >= 0; i--)
        {
            if (units[i].Team != team) continue;
            int cell = CellOf(units[i].Y) * Columns + CellOf(units[i].X);
            int k = --start[cell];
            grid.X[k] = units[i].X;
            grid.Y[k] = units[i].Y;
            grid.Id[k] = i;
        }
    }
}
