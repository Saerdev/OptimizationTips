using System.Numerics;

public static class Solution
{
    public static void FindHits(Bullet[] bullets, Enemy[] enemies, List<Hit> hits)
    {
        foreach (var bullet in bullets)
        {
            // Which enemies is this bullet touching? Two circles overlap when the distance
            // between their centers is less than the sum of their radii.
            var struck = enemies
                .Where(enemy => Vector2.Distance(bullet.Position, enemy.Position) < bullet.Radius + enemy.Radius)
                .ToList();

            foreach (var enemy in struck)
                hits.Add(new Hit(bullet.Id, enemy.Id));
        }
    }
}
