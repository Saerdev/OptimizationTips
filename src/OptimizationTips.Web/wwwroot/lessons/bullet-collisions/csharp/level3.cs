public static class Solution
{
    // Two circles can only overlap if their centers are less than this far apart on x.
    const float Reach = Harness.MaxBulletRadius + Harness.MaxEnemyRadius;

    // Buffers are allocated once and reused every frame (a game does no allocation per frame).
    static float[] bulletX = [], enemyX = [];
    static int[] bulletOrder = [], enemyOrder = [];

    public static void FindHits(Bullet[] bullets, Enemy[] enemies, List<Hit> hits)
    {
        if (bulletX.Length != bullets.Length)
        {
            bulletX = new float[bullets.Length];
            bulletOrder = new int[bullets.Length];
        }
        if (enemyX.Length != enemies.Length)
        {
            enemyX = new float[enemies.Length];
            enemyOrder = new int[enemies.Length];
        }

        // ---- Sort: both lists by x. ----
        for (int i = 0; i < bullets.Length; i++) { bulletX[i] = bullets[i].Position.X; bulletOrder[i] = i; }
        for (int i = 0; i < enemies.Length; i++) { enemyX[i] = enemies[i].Position.X; enemyOrder[i] = i; }
        Array.Sort(bulletX, bulletOrder);
        Array.Sort(enemyX, enemyOrder);

        // ---- Sweep: walk the enemies left to right. The bullets that can touch an enemy form a
        // window in the sorted bullets, and that window only ever moves to the right. ----
        int first = 0;
        for (int k = 0; k < enemyOrder.Length; k++)
        {
            int e = enemyOrder[k];
            float ex = enemyX[k];

            // Bullets this far left can't touch this enemy, nor any enemy after it.
            while (first < bulletX.Length && bulletX[first] <= ex - Reach) first++;

            for (int j = first; j < bulletX.Length && bulletX[j] < ex + Reach; j++)
            {
                int b = bulletOrder[j];
                float reach = bullets[b].Radius + enemies[e].Radius;
                float dx = enemies[e].Position.X - bullets[b].Position.X;
                float dy = enemies[e].Position.Y - bullets[b].Position.Y;
                if (dy >= reach || dy <= -reach) continue;
                if (dx * dx + dy * dy < reach * reach)
                    hits.Add(new Hit(b, e));
            }
        }
    }
}
