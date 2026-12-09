// The soldier's behaviour as a state machine: one enum value per unit, transitions that only read
// what the unit already knows, and one switch that runs the current state.

public static class SoldierBrain
{
    // Expensive, so it runs once per perception tick (every 10 frames), not every frame.
    public static void Sense(Unit self, Perception perception)
    {
        self.Target = perception.NearestEnemy(self, Rules.SightRange);
        bool outnumbered = perception.CountEnemies(self, Rules.CrowdRange) >
                           perception.CountAllies(self, Rules.CrowdRange) + 1;
        self.Ally = outnumbered ? perception.NearestAlly(self, Rules.SightRange) : null;
    }

    // The transitions, highest priority first. Each one is a field read or a distance check.
    static Activity NextState(Unit self)
    {
        if (self.Health < Rules.FleeBelow && self.Target != null)
            return Activity.Flee;
        if (self.Ally != null && !IsWithin(self, self.Ally, Rules.RegroupDistance))
            return Activity.Regroup;
        if (self.Target != null && self.Target.IsAlive)
            return IsWithin(self, self.Target, Rules.AttackRange) ? Activity.Attack : Activity.Chase;
        return Activity.Patrol;
    }

    static bool IsWithin(Unit self, Unit other, float range)
    {
        float dx = other.SeenX - self.X, dy = other.SeenY - self.Y;
        return dx * dx + dy * dy <= range * range;
    }

    public static void Update(Unit self, World world)
    {
        self.State = NextState(self);
        switch (self.State)
        {
            case Activity.Flee:
                Rules.MoveAway(ref self.X, ref self.Y, self.Target.SeenX, self.Target.SeenY);
                break;
            case Activity.Regroup:
                Rules.MoveToward(ref self.X, ref self.Y, self.Ally.SeenX, self.Ally.SeenY);
                break;
            case Activity.Attack:
                if (self.Cooldown == 0)
                {
                    self.Target.PendingDamage += Rules.Damage;
                    self.Cooldown = Rules.AttackCooldown;
                    world.Hits++;
                }
                break;
            case Activity.Chase:
                Rules.MoveToward(ref self.X, ref self.Y, self.Target.SeenX, self.Target.SeenY);
                break;
            default:
                Patrol(self);
                break;
        }
    }

    static void Patrol(Unit self)
    {
        float goalX = self.HeadingOut ? self.PatrolX : self.HomeX;
        float goalY = self.HeadingOut ? self.PatrolY : self.HomeY;
        float dx = goalX - self.X, dy = goalY - self.Y;
        if (dx * dx + dy * dy <= Rules.WaypointReached * Rules.WaypointReached)
        {
            self.HeadingOut = !self.HeadingOut;
            goalX = self.HeadingOut ? self.PatrolX : self.HomeX;
            goalY = self.HeadingOut ? self.PatrolY : self.HomeY;
        }
        Rules.MoveToward(ref self.X, ref self.Y, goalX, goalY);
    }
}
