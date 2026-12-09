// Gameplay: units fight, and everything that happens is announced on the event bus.
// Gameplay never calls the UI, audio or achievements directly; it doesn't even know they exist.

public sealed class Unit
{
    public int Id;
    public string Name;
    public int Team;
    public int MaxHealth;
    public int Health;
    public int Deaths;
    public int RespawnFrame;
    public bool IsDead => Health <= 0;
}

// ---------------------------------------------------------------- events

public sealed class FrameEventArgs : EventArgs { public int Frame { get; init; } }

public sealed class DamageEventArgs : EventArgs
{
    public Unit Attacker { get; init; }
    public Unit Target { get; init; }
    public int Amount { get; init; }
    public bool Critical { get; init; }
    public bool Fatal { get; init; }
}

public sealed class UnitEventArgs : EventArgs
{
    public Unit Unit { get; init; }
    public Unit Killer { get; init; }   // for Died
}

public sealed class LootEventArgs : EventArgs
{
    public int Team { get; init; }
    public int Gold { get; init; }
    public bool Item { get; init; }
}

public sealed class InventoryEventArgs : EventArgs
{
    public int Team { get; init; }
    public int Gold { get; init; }
    public int Items { get; init; }
}

public sealed class AchievementEventArgs : EventArgs { public Achievement Achievement { get; init; } }

// The one place everything is published. Listeners subscribe to what they care about.
public sealed class GameEvents
{
    public event EventHandler<FrameEventArgs> FrameStarted;
    public event EventHandler<DamageEventArgs> Damaged;
    public event EventHandler<UnitEventArgs> Died;
    public event EventHandler<UnitEventArgs> Respawned;
    public event EventHandler<LootEventArgs> LootDropped;
    public event EventHandler<InventoryEventArgs> InventoryChanged;
    public event EventHandler<AchievementEventArgs> AchievementUnlocked;

    public void RaiseFrameStarted(FrameEventArgs e) => FrameStarted?.Invoke(this, e);
    public void RaiseDamaged(DamageEventArgs e) => Damaged?.Invoke(this, e);
    public void RaiseDied(UnitEventArgs e) => Died?.Invoke(this, e);
    public void RaiseRespawned(UnitEventArgs e) => Respawned?.Invoke(this, e);
    public void RaiseLootDropped(LootEventArgs e) => LootDropped?.Invoke(this, e);
    public void RaiseInventoryChanged(InventoryEventArgs e) => InventoryChanged?.Invoke(this, e);
    public void RaiseAchievementUnlocked(AchievementEventArgs e) => AchievementUnlocked?.Invoke(this, e);
}

// ---------------------------------------------------------------- gameplay

// A dead unit drops gold (and sometimes an item) for the team that killed it.
public sealed class LootSystem
{
    readonly GameEvents events;

    public LootSystem(GameEvents events)
    {
        this.events = events;
        events.Died += OnDied;
    }

    void OnDied(object sender, UnitEventArgs e) =>
        events.RaiseLootDropped(new LootEventArgs
        {
            Team = e.Killer.Team,
            Gold = 5 + e.Unit.MaxHealth / 20,
            Item = (e.Unit.Id + e.Unit.Deaths) % 4 == 0,
        });
}

public sealed class Inventory
{
    readonly GameEvents events;
    public int[] Gold { get; } = new int[2];
    public int[] Items { get; } = new int[2];

    public Inventory(GameEvents events)
    {
        this.events = events;
        events.LootDropped += OnLootDropped;
    }

    void OnLootDropped(object sender, LootEventArgs e)
    {
        Gold[e.Team] += e.Gold;
        if (e.Item) Items[e.Team]++;
        events.RaiseInventoryChanged(new InventoryEventArgs { Team = e.Team, Gold = Gold[e.Team], Items = Items[e.Team] });
    }
}

public static class Game
{
    public static Report Run(Scenario scenario)
    {
        var events = new GameEvents();
        var units = new Unit[scenario.Names.Length];
        for (int i = 0; i < units.Length; i++)
            units[i] = new Unit { Id = i, Name = scenario.Names[i], Team = scenario.Team[i], MaxHealth = scenario.MaxHealth[i], Health = scenario.MaxHealth[i] };

        // Everything that reacts to the game subscribes itself; gameplay doesn't hold on to any of it.
        var combatLog = new CombatLog(events);
        var sound = new SoundSystem(events);
        var stats = new StatsTracker(events);
        var achievements = new AchievementTracker(events);
        var toasts = new ToastPanel(events);
        var inventory = new Inventory(events);
        _ = new LootSystem(events);
        var healthBars = units.Select(unit => new HealthBar(events, unit)).ToList();

        var report = new Report();
        for (int frame = 0; frame < Harness.Frames; frame++)
        {
            events.RaiseFrameStarted(new FrameEventArgs { Frame = frame });

            foreach (var unit in units)
            {
                if (unit.IsDead && unit.RespawnFrame == frame)
                {
                    unit.Health = unit.MaxHealth;
                    report.Respawns++;
                    events.RaiseRespawned(new UnitEventArgs { Unit = unit });
                }
            }

            foreach (var attack in scenario.AttacksByFrame[frame])
            {
                var attacker = units[attack.Attacker];
                var target = units[attack.Target];
                if (attacker.IsDead || target.IsDead) continue;

                target.Health = Math.Max(0, target.Health - attack.Damage);
                bool fatal = target.IsDead;
                if (fatal)
                {
                    target.Deaths++;
                    target.RespawnFrame = frame + Harness.RespawnFrames;
                }

                events.RaiseDamaged(new DamageEventArgs
                {
                    Attacker = attacker, Target = target, Amount = attack.Damage, Critical = attack.Critical, Fatal = fatal,
                });
                if (fatal)
                    events.RaiseDied(new UnitEventArgs { Unit = target, Killer = attacker });
            }

            // What's on screen at the end of the frame.
            if (Harness.IsSampleFrame(frame))
            {
                foreach (var bar in healthBars)
                    report.BarChecksum = Harness.Mix(Harness.Mix(report.BarChecksum, bar.Label), (long)MathF.Round(bar.Fill * 1000));
                foreach (var line in combatLog.VisibleLines)
                    report.LogChecksum = Harness.Mix(report.LogChecksum, line);
            }
        }

        report.Hits = stats.Hits;
        report.Kills = stats.Kills;
        (report.Mvp, report.MvpDamage) = stats.Mvp();
        report.LogLines = combatLog.TotalLines;
        report.Toasts = toasts.Shown;
        for (int i = 0; i < Harness.SoundNames.Length; i++)
            report.Sounds[i] = sound.Played.GetValueOrDefault(Harness.SoundNames[i]);
        for (int i = 0; i < Harness.AchievementNames.Length; i++)
            report.AchievementFrames[i] = achievements.UnlockFrames.GetValueOrDefault(Harness.AchievementNames[i], -1);
        for (int t = 0; t < 2; t++)
        {
            report.Gold[t] = inventory.Gold[t];
            report.Items[t] = inventory.Items[t];
        }
        return report;
    }
}
