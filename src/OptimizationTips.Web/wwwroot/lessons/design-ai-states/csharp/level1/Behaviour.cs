// A small behaviour tree library and the soldier's tree. Designers build trees from reusable
// nodes; the tree is ticked from the root for every unit, every frame.

public enum Status { Success, Failure, Running }

public sealed class AiContext
{
    public World World;
    public Unit Self;
}

public abstract class Node
{
    public abstract Status Tick(AiContext context);
}

// Tries its children in priority order until one doesn't fail.
public sealed class Selector(params Node[] children) : Node
{
    public override Status Tick(AiContext context)
    {
        foreach (var child in children)
        {
            var status = child.Tick(context);
            if (status != Status.Failure) return status;
        }
        return Status.Failure;
    }
}

// Runs its children in order until one doesn't succeed.
public sealed class Sequence(params Node[] children) : Node
{
    public override Status Tick(AiContext context)
    {
        foreach (var child in children)
        {
            var status = child.Tick(context);
            if (status != Status.Success) return status;
        }
        return Status.Success;
    }
}

public abstract class Condition : Node
{
    protected abstract bool Check(AiContext context);
    public override Status Tick(AiContext context) => Check(context) ? Status.Success : Status.Failure;
}

// ---- conditions

public sealed class IsHealthBelow(int health) : Condition
{
    protected override bool Check(AiContext c) => c.Self.Health < health;
}

public sealed class IsOutnumbered(float range) : Condition
{
    protected override bool Check(AiContext c) =>
        c.World.Perception.CountEnemies(c.Self, range) > c.World.Perception.CountAllies(c.Self, range) + 1;
}

public sealed class FindNearestEnemy(float range) : Condition
{
    protected override bool Check(AiContext c)
    {
        c.Self.Target = c.World.Perception.NearestEnemy(c.Self, range);
        return c.Self.Target != null;
    }
}

public sealed class FindNearestAlly(float range) : Condition
{
    protected override bool Check(AiContext c)
    {
        c.Self.Ally = c.World.Perception.NearestAlly(c.Self, range);
        return c.Self.Ally != null;
    }
}

public sealed class IsTargetAlive : Condition
{
    protected override bool Check(AiContext c) => c.Self.Target.IsAlive;
}

public sealed class IsTargetInRange(float range) : Condition
{
    protected override bool Check(AiContext c)
    {
        float dx = c.Self.Target.SeenX - c.Self.X, dy = c.Self.Target.SeenY - c.Self.Y;
        return dx * dx + dy * dy <= range * range;
    }
}

// ---- actions

public sealed class Attack : Node
{
    public override Status Tick(AiContext c)
    {
        var self = c.Self;
        self.Activity = Activity.Attack;
        if (self.Cooldown == 0)
        {
            self.Target.PendingDamage += Rules.Damage;
            self.Cooldown = Rules.AttackCooldown;
            c.World.Hits++;
        }
        return Status.Success;
    }
}

public sealed class Chase : Node
{
    public override Status Tick(AiContext c)
    {
        var self = c.Self;
        self.Activity = Activity.Chase;
        Rules.MoveToward(ref self.X, ref self.Y, self.Target.SeenX, self.Target.SeenY);
        return Status.Running;
    }
}

// Fails once the unit is close enough to its ally, so the tree falls through to fighting.
public sealed class FallBackToAlly(float stopDistance) : Node
{
    public override Status Tick(AiContext c)
    {
        var self = c.Self;
        float dx = self.Ally.SeenX - self.X, dy = self.Ally.SeenY - self.Y;
        if (dx * dx + dy * dy <= stopDistance * stopDistance) return Status.Failure;
        self.Activity = Activity.Regroup;
        Rules.MoveToward(ref self.X, ref self.Y, self.Ally.SeenX, self.Ally.SeenY);
        return Status.Running;
    }
}

public sealed class Flee : Node
{
    public override Status Tick(AiContext c)
    {
        var self = c.Self;
        self.Activity = Activity.Flee;
        Rules.MoveAway(ref self.X, ref self.Y, self.Target.SeenX, self.Target.SeenY);
        return Status.Running;
    }
}

public sealed class Patrol : Node
{
    public override Status Tick(AiContext c)
    {
        var self = c.Self;
        self.Activity = Activity.Patrol;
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
        return Status.Running;
    }
}

public static class SoldierBrain
{
    // Highest priority first: run when badly hurt, fall back when outnumbered, otherwise fight
    // the nearest enemy, otherwise patrol.
    public static Node Build() =>
        new Selector(
            new Sequence(new IsHealthBelow(Rules.FleeBelow), new FindNearestEnemy(Rules.SightRange), new Flee()),
            new Sequence(new IsOutnumbered(Rules.CrowdRange), new FindNearestAlly(Rules.SightRange),
                         new FallBackToAlly(Rules.RegroupDistance)),
            new Sequence(new FindNearestEnemy(Rules.SightRange), new IsTargetAlive(),
                new Selector(
                    new Sequence(new IsTargetInRange(Rules.AttackRange), new Attack()),
                    new Chase())),
            new Patrol());
}
