// The soldier's behaviour as three passes: sense (once per perception tick), choose every unit's
// state, then run each state as one loop over the units in it.

public static class SoldierBrain
{
    const float SightSquared = Rules.SightRange * Rules.SightRange;
    const float CrowdSquared = Rules.CrowdRange * Rules.CrowdRange;
    const float AttackSquared = Rules.AttackRange * Rules.AttackRange;
    const float RegroupSquared = Rules.RegroupDistance * Rules.RegroupDistance;

    // One pass over each team's packed picture per unit: the nearest enemy, the crowd count and
    // the nearest ally all come out of the same two loops.
    public static void Sense(World w)
    {
        for (int team = 0; team < 2; team++)
        {
            var own = w.Pictures[team];
            var enemies = w.Pictures[1 - team];
            for (int k = 0; k < own.Count; k++)
            {
                int self = own.Ids[k];
                float sx = own.X[k], sy = own.Y[k];

                int target = World.NoUnit, enemiesNear = 0;
                float best = float.MaxValue;
                for (int j = 0; j < enemies.Count; j++)
                {
                    float dx = enemies.X[j] - sx, dy = enemies.Y[j] - sy;
                    float d2 = dx * dx + dy * dy;
                    if (d2 <= CrowdSquared) enemiesNear++;
                    if (d2 <= SightSquared && d2 < best) { best = d2; target = enemies.Ids[j]; }
                }

                int ally = World.NoUnit, alliesNear = 0;
                best = float.MaxValue;
                for (int j = 0; j < own.Count; j++)
                {
                    if (j == k) continue;
                    float dx = own.X[j] - sx, dy = own.Y[j] - sy;
                    float d2 = dx * dx + dy * dy;
                    if (d2 <= CrowdSquared) alliesNear++;
                    if (d2 <= SightSquared && d2 < best) { best = d2; ally = own.Ids[j]; }
                }

                w.Target[self] = target;
                w.Ally[self] = enemiesNear > alliesNear + 1 ? ally : World.NoUnit;
            }
        }
    }

    // The transitions, highest priority first, for every living unit.
    public static void ChooseStates(World w)
    {
        for (int i = 0; i < w.Count; i++)
        {
            if (!w.IsAlive(i)) continue;
            if (w.Cooldown[i] > 0) w.Cooldown[i]--;

            int target = w.Target[i], ally = w.Ally[i];
            Activity next;
            if (w.Health[i] < Rules.FleeBelow && target != World.NoUnit)
                next = Activity.Flee;
            else if (ally != World.NoUnit && DistanceSquared(w, i, ally) > RegroupSquared)
                next = Activity.Regroup;
            else if (target != World.NoUnit && w.IsAlive(target))
                next = DistanceSquared(w, i, target) <= AttackSquared ? Activity.Attack : Activity.Chase;
            else
                next = Activity.Patrol;
            w.ChangeState(i, next);
        }
    }

    static float DistanceSquared(World w, int self, int other)
    {
        float dx = w.SeenX[other] - w.X[self], dy = w.SeenY[other] - w.Y[self];
        return dx * dx + dy * dy;
    }

    // Each state is one tight loop over its own group: no switch, no virtual call per unit.
    public static void RunStates(World w)
    {
        var group = w.Groups[(int)Activity.Patrol];
        for (int k = 0, n = w.GroupCount[(int)Activity.Patrol]; k < n; k++)
        {
            int i = group[k];
            float goalX = w.HeadingOut[i] ? w.PatrolX[i] : w.HomeX[i];
            float goalY = w.HeadingOut[i] ? w.PatrolY[i] : w.HomeY[i];
            float dx = goalX - w.X[i], dy = goalY - w.Y[i];
            if (dx * dx + dy * dy <= Rules.WaypointReached * Rules.WaypointReached)
            {
                w.HeadingOut[i] = !w.HeadingOut[i];
                goalX = w.HeadingOut[i] ? w.PatrolX[i] : w.HomeX[i];
                goalY = w.HeadingOut[i] ? w.PatrolY[i] : w.HomeY[i];
            }
            Rules.MoveToward(ref w.X[i], ref w.Y[i], goalX, goalY);
        }

        group = w.Groups[(int)Activity.Chase];
        for (int k = 0, n = w.GroupCount[(int)Activity.Chase]; k < n; k++)
        {
            int i = group[k], t = w.Target[i];
            Rules.MoveToward(ref w.X[i], ref w.Y[i], w.SeenX[t], w.SeenY[t]);
        }

        group = w.Groups[(int)Activity.Attack];
        for (int k = 0, n = w.GroupCount[(int)Activity.Attack]; k < n; k++)
        {
            int i = group[k];
            if (w.Cooldown[i] != 0) continue;
            w.PendingDamage[w.Target[i]] += Rules.Damage;
            w.Cooldown[i] = Rules.AttackCooldown;
            w.Hits++;
        }

        group = w.Groups[(int)Activity.Regroup];
        for (int k = 0, n = w.GroupCount[(int)Activity.Regroup]; k < n; k++)
        {
            int i = group[k], a = w.Ally[i];
            Rules.MoveToward(ref w.X[i], ref w.Y[i], w.SeenX[a], w.SeenY[a]);
        }

        group = w.Groups[(int)Activity.Flee];
        for (int k = 0, n = w.GroupCount[(int)Activity.Flee]; k < n; k++)
        {
            int i = group[k], t = w.Target[i];
            Rules.MoveAway(ref w.X[i], ref w.Y[i], w.SeenX[t], w.SeenY[t]);
        }
    }
}
