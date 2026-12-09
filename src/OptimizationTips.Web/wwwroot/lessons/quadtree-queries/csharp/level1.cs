public static class Solution
{
    // Every unit looks at every enemy and keeps the closest one in range.
    public static void FindTargets(Unit[] units, int[] targets)
    {
        const float range2 = Harness.AggroRadius * Harness.AggroRadius;

        for (int i = 0; i < units.Length; i++)
        {
            float x = units[i].X, y = units[i].Y;
            int team = units[i].Team;
            int best = -1;
            float bestDistance2 = float.MaxValue;

            for (int j = 0; j < units.Length; j++)
            {
                if (units[j].Team == team) continue;
                float dx = units[j].X - x, dy = units[j].Y - y;
                float d2 = dx * dx + dy * dy;
                if (d2 <= range2 && d2 < bestDistance2)
                {
                    best = j;
                    bestDistance2 = d2;
                }
            }
            targets[i] = best;
        }
    }
}
