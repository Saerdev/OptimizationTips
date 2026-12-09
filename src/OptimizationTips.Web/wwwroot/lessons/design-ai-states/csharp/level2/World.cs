// The world: soldiers, what they last saw, and the frame loop.

public sealed class Unit
{
    public Unit(int id, UnitSpawn spawn)
    {
        Id = id;
        Team = spawn.Team;
        X = HomeX = spawn.X;
        Y = HomeY = spawn.Y;
        PatrolX = spawn.PatrolX;
        PatrolY = spawn.PatrolY;
        Health = spawn.Health;
    }

    public int Id { get; }
    public int Team { get; }
    public float X, Y;              // where the unit is now
    public float SeenX, SeenY;      // where the last perception tick saw it
    public int Health;
    public int Cooldown;            // frames until the next swing
    public int PendingDamage;       // hits taken this frame, applied at the end of the frame
    public Activity State;          // the state machine's current state
    public bool IsAlive => Health > 0;

    // Patrol: walk out to the patrol point, then back home, and repeat.
    public float HomeX, HomeY, PatrolX, PatrolY;
    public bool HeadingOut = true;

    // What the unit sensed at the last perception tick. None of it can change before the next
    // tick, so it's worked out once there instead of every frame.
    public Unit Target;             // nearest enemy in sight, or null
    public Unit Ally;               // nearest ally in sight when outnumbered, or null
}

// Perception runs every Rules.PerceptionEvery frames and takes a picture of the battlefield:
// who was alive, and where. All AI decisions are made against that picture, so every unit sees the
// same battlefield no matter in which order the units update.
public sealed class Perception
{
    public List<Unit> Seen { get; } = new();

    public void Capture(List<Unit> units)
    {
        Seen.Clear();
        foreach (var unit in units.Where(u => u.IsAlive))
        {
            unit.SeenX = unit.X;
            unit.SeenY = unit.Y;
            Seen.Add(unit);
        }
    }

    static float DistanceSquared(Unit a, Unit b)
    {
        float dx = a.SeenX - b.SeenX, dy = a.SeenY - b.SeenY;
        return dx * dx + dy * dy;
    }

    public Unit NearestEnemy(Unit self, float range) =>
        Seen.Where(u => u.Team != self.Team && DistanceSquared(u, self) <= range * range)
            .MinBy(u => DistanceSquared(u, self));

    public Unit NearestAlly(Unit self, float range) =>
        Seen.Where(u => u.Team == self.Team && u != self && DistanceSquared(u, self) <= range * range)
            .MinBy(u => DistanceSquared(u, self));

    public int CountEnemies(Unit self, float range) =>
        Seen.Count(u => u.Team != self.Team && DistanceSquared(u, self) <= range * range);

    public int CountAllies(Unit self, float range) =>
        Seen.Count(u => u.Team == self.Team && u != self && DistanceSquared(u, self) <= range * range);
}

public sealed class World
{
    public World(Scenario scenario)
    {
        for (int i = 0; i < scenario.Units.Length; i++)
            Units.Add(new Unit(i, scenario.Units[i]));
    }

    public List<Unit> Units { get; } = new();
    public Perception Perception { get; } = new();
    public int Hits { get; set; }

    // Combat resolves at the end of the frame, so a unit that dies this frame still gets its swing in.
    public void ResolveDamage()
    {
        foreach (var unit in Units)
        {
            unit.Health -= unit.PendingDamage;
            unit.PendingDamage = 0;
        }
    }
}

public static class Battle
{
    public static BattleReport Run(Scenario scenario)
    {
        var world = new World(scenario);
        var report = new BattleReport();

        for (int frame = 0; frame < Rules.Frames; frame++)
        {
            // Sensing: the expensive part, once per perception tick.
            if (frame % Rules.PerceptionEvery == 0)
            {
                world.Perception.Capture(world.Units);
                foreach (var unit in world.Perception.Seen)
                    SoldierBrain.Sense(unit, world.Perception);
            }

            // Thinking and acting: cheap checks on what each unit already knows.
            foreach (var unit in world.Units)
            {
                if (!unit.IsAlive) continue;
                if (unit.Cooldown > 0) unit.Cooldown--;
                SoldierBrain.Update(unit, world);
            }

            world.ResolveDamage();

            if (frame % Rules.SampleEvery == Rules.SampleEvery - 1)
                foreach (var state in Enum.GetValues<Activity>())
                    report.ActivitySamples.Add(world.Units.Count(u => u.IsAlive && u.State == state));
        }

        foreach (var unit in world.Units.Where(u => u.IsAlive))
        {
            report.AliveByTeam[unit.Team]++;
            report.TotalHealth += unit.Health;
            report.Checksum += (long)MathF.Round(unit.X) + 3 * (long)MathF.Round(unit.Y);
        }
        report.Hits = world.Hits;
        return report;
    }
}
