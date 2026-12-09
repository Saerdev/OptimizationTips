// The world as arrays: one entry per unit id, the perception picture packed per team, and every
// unit filed under the state it's in.

public sealed class TeamPicture
{
    public TeamPicture(int capacity)
    {
        Ids = new int[capacity];
        X = new float[capacity];
        Y = new float[capacity];
    }

    public int Count;
    public readonly int[] Ids;      // the team's living units at the last perception tick, in id order
    public readonly float[] X, Y;   // where they were
}

public sealed class World
{
    public const int NoUnit = -1;
    public const int StateCount = 5;

    public World(Scenario scenario)
    {
        Count = scenario.Units.Length;
        X = new float[Count]; Y = new float[Count];
        SeenX = new float[Count]; SeenY = new float[Count];
        Team = new int[Count]; Health = new int[Count];
        Cooldown = new int[Count]; PendingDamage = new int[Count];
        HomeX = new float[Count]; HomeY = new float[Count];
        PatrolX = new float[Count]; PatrolY = new float[Count];
        HeadingOut = new bool[Count];
        Target = new int[Count]; Ally = new int[Count];
        State = new Activity[Count];
        SlotInGroup = new int[Count];
        Pictures = [new TeamPicture(Count), new TeamPicture(Count)];
        for (int s = 0; s < StateCount; s++) Groups[s] = new int[Count];

        for (int i = 0; i < Count; i++)
        {
            var spawn = scenario.Units[i];
            Team[i] = spawn.Team;
            X[i] = HomeX[i] = spawn.X;
            Y[i] = HomeY[i] = spawn.Y;
            PatrolX[i] = spawn.PatrolX;
            PatrolY[i] = spawn.PatrolY;
            Health[i] = spawn.Health;
            HeadingOut[i] = true;
            Target[i] = Ally[i] = NoUnit;
            AddToGroup(i, Activity.Patrol);
        }
    }

    public readonly int Count;
    public readonly float[] X, Y, SeenX, SeenY;
    public readonly int[] Team, Health, Cooldown, PendingDamage;
    public readonly float[] HomeX, HomeY, PatrolX, PatrolY;
    public readonly bool[] HeadingOut;
    public readonly int[] Target, Ally;         // sensed at the last perception tick, or NoUnit
    public readonly TeamPicture[] Pictures;
    public int Hits;

    // Groups[state] holds the ids of every living unit in that state, packed at the front.
    public readonly Activity[] State;
    public readonly int[][] Groups = new int[StateCount][];
    public readonly int[] GroupCount = new int[StateCount];
    readonly int[] SlotInGroup;

    public bool IsAlive(int unit) => Health[unit] > 0;

    void AddToGroup(int unit, Activity state)
    {
        int s = (int)state;
        State[unit] = state;
        SlotInGroup[unit] = GroupCount[s];
        Groups[s][GroupCount[s]++] = unit;
    }

    // Swap-remove: the group's last unit takes the leaving unit's slot.
    void RemoveFromGroup(int unit)
    {
        int s = (int)State[unit];
        int slot = SlotInGroup[unit];
        int last = Groups[s][--GroupCount[s]];
        Groups[s][slot] = last;
        SlotInGroup[last] = slot;
    }

    public void ChangeState(int unit, Activity state)
    {
        if (State[unit] == state) return;
        RemoveFromGroup(unit);
        AddToGroup(unit, state);
    }

    public void CapturePicture()
    {
        Pictures[0].Count = Pictures[1].Count = 0;
        for (int i = 0; i < Count; i++)
        {
            if (!IsAlive(i)) continue;
            SeenX[i] = X[i];
            SeenY[i] = Y[i];
            var picture = Pictures[Team[i]];
            int k = picture.Count++;
            picture.Ids[k] = i;
            picture.X[k] = X[i];
            picture.Y[k] = Y[i];
        }
    }

    // Combat resolves at the end of the frame; the dead leave their state group.
    public void ResolveDamage()
    {
        for (int i = 0; i < Count; i++)
        {
            if (PendingDamage[i] == 0) continue;
            Health[i] -= PendingDamage[i];
            PendingDamage[i] = 0;
            if (!IsAlive(i)) RemoveFromGroup(i);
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
            if (frame % Rules.PerceptionEvery == 0)
            {
                world.CapturePicture();
                SoldierBrain.Sense(world);
            }

            SoldierBrain.ChooseStates(world);
            SoldierBrain.RunStates(world);
            world.ResolveDamage();

            if (frame % Rules.SampleEvery == Rules.SampleEvery - 1)
                for (int s = 0; s < World.StateCount; s++)
                    report.ActivitySamples.Add(world.GroupCount[s]);
        }

        for (int i = 0; i < world.Count; i++)
        {
            if (!world.IsAlive(i)) continue;
            report.AliveByTeam[world.Team[i]]++;
            report.TotalHealth += world.Health[i];
            report.Checksum += (long)MathF.Round(world.X[i]) + 3 * (long)MathF.Round(world.Y[i]);
        }
        report.Hits = world.Hits;
        return report;
    }
}
