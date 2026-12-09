// Everything that reacts to the game, now as systems. Each one owns all of its data
// (every health bar, not one bar object per unit) and reads its queues once per frame.
// The work per event is the same as before: one refresh, one log line, one sound per event.

public sealed class HealthBarSystem
{
    readonly Unit[] units;
    readonly EventQueues queues;
    public float[] Fill { get; }
    public string[] Label { get; }

    public HealthBarSystem(Unit[] units, EventQueues queues)
    {
        this.units = units;
        this.queues = queues;
        Fill = new float[units.Length];
        Label = new string[units.Length];
        foreach (var unit in units) Refresh(unit.Id, unit.Health);
    }

    public void Update()
    {
        foreach (var e in queues.Respawn.All) Refresh(e.Unit, units[e.Unit].MaxHealth);
        foreach (var e in queues.Damage.All) Refresh(e.Target, e.HealthAfter);
    }

    void Refresh(int unit, int health)
    {
        int max = units[unit].MaxHealth;
        Fill[unit] = health / (float)max;
        Label[unit] = $"{health}/{max}";
    }
}

public sealed class CombatLog(Unit[] units, EventQueues queues)
{
    readonly List<string> lines = new();
    public int TotalLines { get; private set; }

    public void Update()
    {
        foreach (var e in queues.Damage.All)
        {
            lines.Add($"{units[e.Attacker].Name} hits {units[e.Target].Name} for {e.Amount}{(e.Critical ? " (critical)" : "")}{(e.Fatal ? " and kills them" : "")}");
            TotalLines++;
            if (lines.Count > Harness.LogCapacity) lines.RemoveAt(0);
        }
    }

    public IEnumerable<string> VisibleLines => lines.Skip(Math.Max(0, lines.Count - Harness.VisibleLogLines));
}

public sealed class SoundSystem(EventQueues queues)
{
    const int Hit = 0, Crit = 1, Death = 2, Fanfare = 3;   // indices into Harness.SoundNames
    readonly int[] voicesThisFrame = new int[Harness.SoundNames.Length];
    public int[] Played { get; } = new int[Harness.SoundNames.Length];

    public void Update()
    {
        Array.Clear(voicesThisFrame);
        foreach (var e in queues.Damage.All) Play(e.Critical ? Crit : Hit);
        for (int i = 0; i < queues.Death.Count; i++) Play(Death);
        for (int i = 0; i < queues.Achievement.Count; i++) Play(Fanfare);
    }

    void Play(int sound)
    {
        if (voicesThisFrame[sound] >= Harness.VoicesPerSound) return; // the mixer would drop it anyway
        voicesThisFrame[sound]++;
        Played[sound]++;
    }
}

public sealed class StatsSystem(Unit[] units, EventQueues queues)
{
    readonly long[] damageByUnit = new long[units.Length];
    public int Hits { get; private set; }
    public int Kills { get; private set; }

    public void Update()
    {
        foreach (var e in queues.Damage.All)
        {
            Hits++;
            damageByUnit[e.Attacker] += e.Amount;
        }
        Kills += queues.Death.Count;
    }

    public (string Name, long Damage) Mvp()
    {
        int best = 0;
        for (int i = 1; i < units.Length; i++)
            if (damageByUnit[i] > damageByUnit[best] ||
                damageByUnit[i] == damageByUnit[best] && string.CompareOrdinal(units[i].Name, units[best].Name) < 0)
                best = i;
        return (units[best].Name, damageByUnit[best]);
    }
}

// All six achievements in one system: their state is a few counters, checked as events are read.
public sealed class AchievementSystem(Unit[] units, EventQueues queues, Inventory inventory)
{
    const int FirstBlood = 0, HeavyHitter = 1, Massacre = 2, Centurion = 3, Prospector = 4, Hoarder = 5;
    int kills;
    public int[] UnlockFrames { get; } = Enumerable.Repeat(-1, Harness.AchievementNames.Length).ToArray();

    public void Update(int frame)
    {
        foreach (var e in queues.Damage.All)
            if (units[e.Attacker].Team == Harness.PlayerTeam && e.Amount >= Harness.HeavyHitterDamage)
                Unlock(HeavyHitter, frame);

        int killsThisFrame = 0;
        foreach (var e in queues.Death.All)
        {
            if (units[e.Killer].Team != Harness.PlayerTeam) continue;
            kills++;
            killsThisFrame++;
            Unlock(FirstBlood, frame);
            if (killsThisFrame >= Harness.MassacreKills) Unlock(Massacre, frame);
            if (kills >= Harness.CenturionKills) Unlock(Centurion, frame);
        }

        if (inventory.Gold[Harness.PlayerTeam] >= Harness.ProspectorGold) Unlock(Prospector, frame);
        if (inventory.Items[Harness.PlayerTeam] >= Harness.HoarderItems) Unlock(Hoarder, frame);
    }

    void Unlock(int achievement, int frame)
    {
        if (UnlockFrames[achievement] >= 0) return;
        UnlockFrames[achievement] = frame;
        queues.Achievement.Push(new AchievementEvent { Achievement = achievement });
    }
}

public sealed class ToastPanel(EventQueues queues)
{
    readonly List<string> toasts = new();
    public int Shown => toasts.Count;

    public void Update()
    {
        foreach (var e in queues.Achievement.All)
            toasts.Add($"Achievement unlocked: {Harness.AchievementNames[e.Achievement]}");
    }
}
