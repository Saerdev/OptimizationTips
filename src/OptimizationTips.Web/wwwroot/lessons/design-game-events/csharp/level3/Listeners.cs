// Everything that reacts to the game, as systems that treat a frame's queue as one batch:
// first gather what changed, then do the expensive part once per thing that changed.

public sealed class HealthBarSystem
{
    readonly Unit[] units;
    readonly EventQueues queues;
    readonly bool[] dirty;
    readonly List<int> dirtyUnits = new();
    public float[] Fill { get; }
    public string[] Label { get; }

    public HealthBarSystem(Unit[] units, EventQueues queues)
    {
        this.units = units;
        this.queues = queues;
        dirty = new bool[units.Length];
        Fill = new float[units.Length];
        Label = new string[units.Length];
        foreach (var unit in units) Refresh(unit.Id);
    }

    public void Update()
    {
        // 1. Which bars changed this frame? A unit hit 20 times is marked once.
        foreach (var e in queues.Respawn.All) MarkDirty(e.Unit);
        foreach (var e in queues.Damage.All) MarkDirty(e.Target);

        // 2. Rebuild each of them once, from the health it has now: that's what goes on screen.
        foreach (int unit in dirtyUnits)
        {
            Refresh(unit);
            dirty[unit] = false;
        }
        dirtyUnits.Clear();
    }

    void MarkDirty(int unit)
    {
        if (dirty[unit]) return;
        dirty[unit] = true;
        dirtyUnits.Add(unit);
    }

    void Refresh(int unit)
    {
        var u = units[unit];
        Fill[unit] = u.Health / (float)u.MaxHealth;
        Label[unit] = $"{u.Health}/{u.MaxHealth}";
    }
}

// Keeps the last 100 hits as data and only turns the visible ones into text.
public sealed class CombatLog(Unit[] units, EventQueues queues)
{
    readonly DamageEvent[] history = new DamageEvent[Harness.LogCapacity];   // ring buffer
    readonly List<string> visible = new();
    public int TotalLines { get; private set; }

    public void Update()
    {
        var hits = queues.Damage.All;
        if (hits.Length == 0) return;

        // Only the newest 100 can survive in the scrollback; older ones this frame would be pushed out anyway.
        for (int i = Math.Max(0, hits.Length - Harness.LogCapacity); i < hits.Length; i++)
            history[(TotalLines + i) % Harness.LogCapacity] = hits[i];
        TotalLines += hits.Length;

        // The log window changed: format its lines, once per frame.
        visible.Clear();
        int shown = Math.Min(Harness.VisibleLogLines, TotalLines);
        for (int line = TotalLines - shown; line < TotalLines; line++)
            visible.Add(Format(history[line % Harness.LogCapacity]));
    }

    string Format(in DamageEvent e) =>
        $"{units[e.Attacker].Name} hits {units[e.Target].Name} for {e.Amount}{(e.Critical ? " (critical)" : "")}{(e.Fatal ? " and kills them" : "")}";

    public IEnumerable<string> VisibleLines => visible;
}

public sealed class SoundSystem(EventQueues queues)
{
    const int Hit = 0, Crit = 1, Death = 2, Fanfare = 3;   // indices into Harness.SoundNames
    public int[] Played { get; } = new int[Harness.SoundNames.Length];

    public void Update()
    {
        int crits = 0;
        foreach (var e in queues.Damage.All) if (e.Critical) crits++;

        // Count requests per sound, then play as many as the mixer has voices for.
        Play(Hit, queues.Damage.Count - crits);
        Play(Crit, crits);
        Play(Death, queues.Death.Count);
        Play(Fanfare, queues.Achievement.Count);
    }

    void Play(int sound, int requests) => Played[sound] += Math.Min(requests, Harness.VoicesPerSound);
}

public sealed class StatsSystem(Unit[] units, EventQueues queues)
{
    readonly long[] damageByUnit = new long[units.Length];
    public int Hits { get; private set; }
    public int Kills { get; private set; }

    public void Update()
    {
        foreach (var e in queues.Damage.All) damageByUnit[e.Attacker] += e.Amount;
        Hits += queues.Damage.Count;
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

// Aggregate the frame first (biggest hit, kills), then check each achievement once.
public sealed class AchievementSystem(Unit[] units, EventQueues queues, Inventory inventory)
{
    const int FirstBlood = 0, HeavyHitter = 1, Massacre = 2, Centurion = 3, Prospector = 4, Hoarder = 5;
    int kills;
    public int[] UnlockFrames { get; } = Enumerable.Repeat(-1, Harness.AchievementNames.Length).ToArray();

    public void Update(int frame)
    {
        int biggestHit = 0;
        foreach (var e in queues.Damage.All)
            if (e.Amount > biggestHit && units[e.Attacker].Team == Harness.PlayerTeam)
                biggestHit = e.Amount;

        int killsThisFrame = 0;
        foreach (var e in queues.Death.All)
            if (units[e.Killer].Team == Harness.PlayerTeam) killsThisFrame++;
        kills += killsThisFrame;

        if (biggestHit >= Harness.HeavyHitterDamage) Unlock(HeavyHitter, frame);
        if (kills >= 1) Unlock(FirstBlood, frame);
        if (killsThisFrame >= Harness.MassacreKills) Unlock(Massacre, frame);
        if (kills >= Harness.CenturionKills) Unlock(Centurion, frame);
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
