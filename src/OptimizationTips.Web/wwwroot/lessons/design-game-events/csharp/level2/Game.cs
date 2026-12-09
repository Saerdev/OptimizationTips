// Gameplay: units fight, and everything that happens is pushed onto a queue as a small struct.
// Nothing reacts yet. After gameplay, each system reads the queues it cares about, in a fixed order.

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

// ---------------------------------------------------------------- events: plain data, no references

public struct DamageEvent
{
    public int Attacker, Target, Amount, HealthAfter;
    public bool Critical, Fatal;
}

public struct DeathEvent { public int Unit, Killer; }
public struct RespawnEvent { public int Unit; }
public struct LootEvent { public int Team, Gold; public bool Item; }
public struct AchievementEvent { public int Achievement; }   // index into Harness.AchievementNames

// A growable array that is emptied, not freed, at the start of every frame: no allocations once it's warm.
public sealed class EventQueue<T> where T : struct
{
    T[] items = new T[64];
    public int Count { get; private set; }

    public void Push(in T e)
    {
        if (Count == items.Length) Array.Resize(ref items, Count * 2);
        items[Count++] = e;
    }

    public ReadOnlySpan<T> All => new(items, 0, Count);
    public void Clear() => Count = 0;
}

// One queue per event type. Events raised this frame are processed this frame, then dropped.
public sealed class EventQueues
{
    public readonly EventQueue<DamageEvent> Damage = new();
    public readonly EventQueue<DeathEvent> Death = new();
    public readonly EventQueue<RespawnEvent> Respawn = new();
    public readonly EventQueue<LootEvent> Loot = new();
    public readonly EventQueue<AchievementEvent> Achievement = new();

    public void Clear()
    {
        Damage.Clear(); Death.Clear(); Respawn.Clear(); Loot.Clear(); Achievement.Clear();
    }
}

// ---------------------------------------------------------------- gameplay

public sealed class CombatSystem(Unit[] units, EventQueues queues)
{
    public int Respawns { get; private set; }

    public void Update(int frame, Attack[] attacks)
    {
        foreach (var unit in units)
        {
            if (unit.IsDead && unit.RespawnFrame == frame)
            {
                unit.Health = unit.MaxHealth;
                Respawns++;
                queues.Respawn.Push(new RespawnEvent { Unit = unit.Id });
            }
        }

        foreach (var attack in attacks)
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

            queues.Damage.Push(new DamageEvent
            {
                Attacker = attacker.Id, Target = target.Id, Amount = attack.Damage, HealthAfter = target.Health,
                Critical = attack.Critical, Fatal = fatal,
            });
            if (fatal)
                queues.Death.Push(new DeathEvent { Unit = target.Id, Killer = attacker.Id });
        }
    }
}

// Reads this frame's deaths, writes this frame's loot.
public sealed class LootSystem(Unit[] units, EventQueues queues)
{
    public void Update()
    {
        foreach (var death in queues.Death.All)
        {
            var victim = units[death.Unit];
            queues.Loot.Push(new LootEvent
            {
                Team = units[death.Killer].Team,
                Gold = 5 + victim.MaxHealth / 20,
                Item = (victim.Id + victim.Deaths) % 4 == 0,
            });
        }
    }
}

public sealed class Inventory(EventQueues queues)
{
    public int[] Gold { get; } = new int[2];
    public int[] Items { get; } = new int[2];

    public void Update()
    {
        foreach (var loot in queues.Loot.All)
        {
            Gold[loot.Team] += loot.Gold;
            if (loot.Item) Items[loot.Team]++;
        }
    }
}

public static class Game
{
    public static Report Run(Scenario scenario)
    {
        var queues = new EventQueues();
        var units = new Unit[scenario.Names.Length];
        for (int i = 0; i < units.Length; i++)
            units[i] = new Unit { Id = i, Name = scenario.Names[i], Team = scenario.Team[i], MaxHealth = scenario.MaxHealth[i], Health = scenario.MaxHealth[i] };

        var combat = new CombatSystem(units, queues);
        var loot = new LootSystem(units, queues);
        var inventory = new Inventory(queues);
        var achievements = new AchievementSystem(units, queues, inventory);
        var healthBars = new HealthBarSystem(units, queues);
        var combatLog = new CombatLog(units, queues);
        var sound = new SoundSystem(queues);
        var stats = new StatsSystem(units, queues);
        var toasts = new ToastPanel(queues);

        var report = new Report();
        for (int frame = 0; frame < Harness.Frames; frame++)
        {
            queues.Clear();

            // The order of the frame is written down in one place: a system only runs after
            // every system that produces the events it reads.
            combat.Update(frame, scenario.AttacksByFrame[frame]);
            loot.Update();
            inventory.Update();
            achievements.Update(frame);
            healthBars.Update();
            combatLog.Update();
            sound.Update();
            stats.Update();
            toasts.Update();

            if (Harness.IsSampleFrame(frame))
            {
                for (int i = 0; i < units.Length; i++)
                    report.BarChecksum = Harness.Mix(Harness.Mix(report.BarChecksum, healthBars.Label[i]), (long)MathF.Round(healthBars.Fill[i] * 1000));
                foreach (var line in combatLog.VisibleLines)
                    report.LogChecksum = Harness.Mix(report.LogChecksum, line);
            }
        }

        report.Respawns = combat.Respawns;
        report.Hits = stats.Hits;
        report.Kills = stats.Kills;
        (report.Mvp, report.MvpDamage) = stats.Mvp();
        report.LogLines = combatLog.TotalLines;
        report.Toasts = toasts.Shown;
        sound.Played.CopyTo(report.Sounds, 0);
        achievements.UnlockFrames.CopyTo(report.AchievementFrames, 0);
        for (int t = 0; t < 2; t++)
        {
            report.Gold[t] = inventory.Gold[t];
            report.Items[t] = inventory.Items[t];
        }
        return report;
    }
}
