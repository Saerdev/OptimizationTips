public static class Solution
{
    public static void FindHits(Bullet[] bullets, Enemy[] enemies, List<Hit> hits)
    {
        for (int b = 0; b < bullets.Length; b++)
        {
            // Read the bullet once, into locals.
            float bx = bullets[b].Position.X, by = bullets[b].Position.Y, br = bullets[b].Radius;

            for (int e = 0; e < enemies.Length; e++)
            {
                ref readonly var enemy = ref enemies[e]; // no copy of the struct
                float reach = br + enemy.Radius;

                // Cheapest test first: most enemies are too far away on x alone.
                float dx = enemy.Position.X - bx;
                if (dx >= reach || dx <= -reach) continue;
                float dy = enemy.Position.Y - by;
                if (dy >= reach || dy <= -reach) continue;

                // Compare squared distances: d < r  <=>  d² < r² (both are positive). No square root.
                if (dx * dx + dy * dy < reach * reach)
                    hits.Add(new Hit(b, e));
            }
        }
    }
}
