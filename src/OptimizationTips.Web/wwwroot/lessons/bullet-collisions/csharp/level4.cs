public static class Solution
{
    // A cell is as wide as the biggest possible reach (largest bullet + largest enemy radius), so a
    // bullet can only touch enemies whose center is in its own cell or one of the 8 around it.
    const float CellSize = Harness.MaxBulletRadius + Harness.MaxEnemyRadius; // 36 px
    const int Columns = (int)(Harness.Width / CellSize) + 1;
    const int Rows = (int)(Harness.Height / CellSize) + 1;

    // Buffers are allocated once and reused every frame (a game does no allocation per frame).
    static readonly int[] cellStart = new int[Columns * Rows + 1];
    static int[] cellOf = [], ids = [];
    static float[] xs = [], ys = [], radii = [];

    public static void FindHits(Bullet[] bullets, Enemy[] enemies, List<Hit> hits)
    {
        int n = enemies.Length;
        if (ids.Length != n)
        {
            cellOf = new int[n]; ids = new int[n];
            xs = new float[n]; ys = new float[n]; radii = new float[n];
        }

        // ---- Build: counting sort of the enemies by cell, into flat arrays. ----
        Array.Clear(cellStart);
        for (int e = 0; e < n; e++)
        {
            int cell = (int)(enemies[e].Position.Y / CellSize) * Columns + (int)(enemies[e].Position.X / CellSize);
            cellOf[e] = cell;
            cellStart[cell]++;
        }
        // Running totals: cellStart[c] is now where cell c *ends*...
        for (int c = 1; c < cellStart.Length; c++) cellStart[c] += cellStart[c - 1];
        // ...and filling each cell from the back leaves it pointing at where cell c starts.
        for (int e = n - 1; e >= 0; e--)
        {
            int slot = --cellStart[cellOf[e]];
            ids[slot] = e;
            xs[slot] = enemies[e].Position.X;
            ys[slot] = enemies[e].Position.Y;
            radii[slot] = enemies[e].Radius;
        }

        // ---- Query: each bullet looks at the 3 × 3 cells around its own. ----
        for (int b = 0; b < bullets.Length; b++)
        {
            float bx = bullets[b].Position.X, by = bullets[b].Position.Y, br = bullets[b].Radius;
            int col = (int)(bx / CellSize), row = (int)(by / CellSize);
            int colFrom = Math.Max(col - 1, 0), colTo = Math.Min(col + 1, Columns - 1);

            for (int r = Math.Max(row - 1, 0); r <= Math.Min(row + 1, Rows - 1); r++)
            {
                // Three cells side by side in a row are stored next to each other: one range.
                int end = cellStart[r * Columns + colTo + 1];
                for (int k = cellStart[r * Columns + colFrom]; k < end; k++)
                {
                    float reach = br + radii[k];
                    float dx = xs[k] - bx, dy = ys[k] - by;
                    if (dx * dx + dy * dy < reach * reach)
                        hits.Add(new Hit(b, ids[k]));
                }
            }
        }
    }
}
