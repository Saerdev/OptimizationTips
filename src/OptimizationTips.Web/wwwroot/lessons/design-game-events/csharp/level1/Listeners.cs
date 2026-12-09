// Everything that reacts to the game. Each listener subscribes to the events it cares about
// and does its job the moment one is raised. Adding a feature means adding a listener;
// gameplay code never changes.

// One per unit, floating above its head. The UI only talks to the event bus, never to
// gameplay objects, so bars can come and go without gameplay knowing.
public sealed class HealthBar
{
    readonly int unitId;
    public float Fill { get; private set; }
    public string Label { get; private set; }

    public HealthBar(GameEvents events, Unit unit)
    {
        unitId = unit.Id;
        Refresh(unit);
        events.Damaged += (_, e) => { if (e.Target.Id == unitId) Refresh(e.Target); };
        events.Respawned += (_, e) => { if (e.Unit.Id == unitId) Refresh(e.Unit); };
    }

    void Refresh(Unit unit)
    {
        Fill = unit.Health / (float)unit.MaxHealth;
        Label = $"{unit.Health}/{unit.MaxHealth}";
    }
}

public sealed class CombatLog
{
    readonly List<string> lines = new();
    public int TotalLines { get; private set; }

    public CombatLog(GameEvents events) => events.Damaged += OnDamaged;

    void OnDamaged(object sender, DamageEventArgs e)
    {
        lines.Add($"{e.Attacker.Name} hits {e.Target.Name} for {e.Amount}{(e.Critical ? " (critical)" : "")}{(e.Fatal ? " and kills them" : "")}");
        TotalLines++;
        if (lines.Count > Harness.LogCapacity) lines.RemoveAt(0);
    }

    public IEnumerable<string> VisibleLines => lines.Skip(Math.Max(0, lines.Count - Harness.VisibleLogLines));
}

public sealed class SoundSystem
{
    readonly Dictionary<string, int> voicesThisFrame = new();
    public Dictionary<string, int> Played { get; } = new();

    public SoundSystem(GameEvents events)
    {
        events.FrameStarted += (_, _) => voicesThisFrame.Clear();
        events.Damaged += (_, e) => Play(e.Critical ? "crit" : "hit");
        events.Died += (_, _) => Play("death");
        events.AchievementUnlocked += (_, _) => Play("fanfare");
    }

    void Play(string sound)
    {
        int voices = voicesThisFrame.GetValueOrDefault(sound);
        if (voices >= Harness.VoicesPerSound) return; // the mixer would drop it anyway
        voicesThisFrame[sound] = voices + 1;
        Played[sound] = Played.GetValueOrDefault(sound) + 1;
    }
}

// The end-of-match scoreboard.
public sealed class StatsTracker
{
    readonly Dictionary<string, long> damageByUnit = new();
    public int Hits { get; private set; }
    public int Kills { get; private set; }

    public StatsTracker(GameEvents events)
    {
        events.Damaged += (_, e) =>
        {
            Hits++;
            damageByUnit[e.Attacker.Name] = damageByUnit.GetValueOrDefault(e.Attacker.Name) + e.Amount;
        };
        events.Died += (_, _) => Kills++;
    }

    public (string Name, long Damage) Mvp() => damageByUnit
        .OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.Ordinal)
        .Select(kv => (kv.Key, kv.Value)).First();
}

// ---------------------------------------------------------------- achievements

public abstract class Achievement
{
    readonly GameEvents events;
    public string Name { get; }
    public bool Unlocked { get; private set; }

    protected Achievement(GameEvents events, string name)
    {
        this.events = events;
        Name = name;
    }

    protected void Unlock()
    {
        if (Unlocked) return;
        Unlocked = true;
        events.RaiseAchievementUnlocked(new AchievementEventArgs { Achievement = this });
    }
}

public sealed class FirstBlood : Achievement
{
    public FirstBlood(GameEvents events) : base(events, "First Blood") =>
        events.Died += (_, e) => { if (e.Killer.Team == Harness.PlayerTeam) Unlock(); };
}

public sealed class HeavyHitter : Achievement
{
    public HeavyHitter(GameEvents events) : base(events, "Heavy Hitter") =>
        events.Damaged += (_, e) => { if (e.Attacker.Team == Harness.PlayerTeam && e.Amount >= Harness.HeavyHitterDamage) Unlock(); };
}

public sealed class Massacre : Achievement
{
    int killsThisFrame;

    public Massacre(GameEvents events) : base(events, "Massacre")
    {
        events.FrameStarted += (_, _) => killsThisFrame = 0;
        events.Died += (_, e) => { if (e.Killer.Team == Harness.PlayerTeam && ++killsThisFrame >= Harness.MassacreKills) Unlock(); };
    }
}

public sealed class Centurion : Achievement
{
    int kills;

    public Centurion(GameEvents events) : base(events, "Centurion") =>
        events.Died += (_, e) => { if (e.Killer.Team == Harness.PlayerTeam && ++kills >= Harness.CenturionKills) Unlock(); };
}

public sealed class Prospector : Achievement
{
    public Prospector(GameEvents events) : base(events, "Prospector") =>
        events.InventoryChanged += (_, e) => { if (e.Team == Harness.PlayerTeam && e.Gold >= Harness.ProspectorGold) Unlock(); };
}

public sealed class Hoarder : Achievement
{
    public Hoarder(GameEvents events) : base(events, "Hoarder") =>
        events.InventoryChanged += (_, e) => { if (e.Team == Harness.PlayerTeam && e.Items >= Harness.HoarderItems) Unlock(); };
}

// Creates the achievements and remembers when each one was unlocked (for the profile page).
public sealed class AchievementTracker
{
    int frame;
    public List<Achievement> All { get; }
    public Dictionary<string, int> UnlockFrames { get; } = new();

    public AchievementTracker(GameEvents events)
    {
        events.FrameStarted += (_, e) => frame = e.Frame;
        events.AchievementUnlocked += (_, e) => UnlockFrames[e.Achievement.Name] = frame;
        All = new List<Achievement>
        {
            new FirstBlood(events), new HeavyHitter(events), new Massacre(events),
            new Centurion(events), new Prospector(events), new Hoarder(events),
        };
    }
}

// "Achievement unlocked!" pop-ups.
public sealed class ToastPanel
{
    readonly List<string> toasts = new();
    public int Shown => toasts.Count;

    public ToastPanel(GameEvents events) =>
        events.AchievementUnlocked += (_, e) => toasts.Add($"Achievement unlocked: {e.Achievement.Name}");
}
