// The harness builds the test data and runs the game loop. It's identical for every level,
// so the timings compare like with like. Setup is not timed; Execute is.

public enum Stat { MaxHealth, Attack, Defense, Speed, CritChance, CritDamage }

// The usual RPG stacking rules. Modifiers are applied in ascending Order; by default a flat bonus
// comes first, then additive percentages (summed: +10% and +20% make +30%), then multiplicative
// ones (each multiplies the running total). A designer can give a modifier a custom Order to move it.
public enum ModifierType { Flat = 100, PercentAdd = 200, PercentMult = 300 }

public sealed record Modifier(Stat Stat, ModifierType Type, float Value, int Order);

public sealed record Item(string Name, Modifier[] Modifiers);

public sealed record BuffDefinition(string Name, Modifier[] Modifiers, int DurationFrames);

public sealed record UnitTemplate(float[] BaseStats, Item[] Gear);

// One thing that happens to a unit during a frame: a buff (or debuff) lands on it, or it swaps
// the item in one equipment slot (Item == null takes it off).
public readonly record struct GameEvent(int Unit, BuffDefinition Buff, int Slot, Item Item);

public sealed class Scenario
{
    public UnitTemplate[] Units { get; init; }
    public GameEvent[][] EventsByFrame { get; init; } // what happens at the start of each frame
}

public sealed record BattleReport(int Units, int Frames, int Events, long Travelled, long DamageRolled, long Checksum);

public static class Harness
{
    public const int Frames = 60;           // one second at 60 frames per second
    public const int StatCount = 6;
    public const int EquipmentSlots = 4;    // weapon, armor, helmet, trinket
    public const int SampleEvery = 20;      // the stats checksum is taken on frames 19, 39, 59, ...

    // size = number of units in the battle.
    public static Scenario Setup(int size)
    {
        var random = new Random(42);
        Stat[] stats = Enum.GetValues<Stat>();

        Modifier Mod(Stat stat, ModifierType type, float value) => new(stat, type, value, (int)type);

        // The item catalog: 4 slots x 12 items, each with 2 to 4 modifiers.
        var catalog = new Item[EquipmentSlots][];
        for (int slot = 0; slot < EquipmentSlots; slot++)
        {
            catalog[slot] = new Item[12];
            for (int i = 0; i < 12; i++)
            {
                var mods = new Modifier[random.Next(2, 5)];
                for (int m = 0; m < mods.Length; m++)
                {
                    var stat = stats[random.Next(stats.Length)];
                    int kind = random.Next(10);
                    mods[m] = kind < 6 ? Mod(stat, ModifierType.Flat, random.Next(2, 25))
                            : kind < 9 ? Mod(stat, ModifierType.PercentAdd, random.Next(5, 21) / 100f)
                            : Mod(stat, ModifierType.PercentMult, random.Next(5, 16) / 100f);
                }
                catalog[slot][i] = new Item($"item-{slot}-{i}", mods);
            }
        }

        // Buffs and debuffs. A few have a custom Order, e.g. "Sundered" applies its flat
        // defense penalty after the percentages.
        var buffs = new[]
        {
            new BuffDefinition("War Cry", [Mod(Stat.Attack, ModifierType.PercentAdd, 0.20f)], 300),
            new BuffDefinition("Haste", [Mod(Stat.Speed, ModifierType.PercentMult, 0.25f)], 90),
            new BuffDefinition("Stone Skin", [Mod(Stat.Defense, ModifierType.Flat, 15), Mod(Stat.Speed, ModifierType.PercentAdd, -0.10f)], 480),
            new BuffDefinition("Sundered", [new Modifier(Stat.Defense, ModifierType.Flat, -8, 350)], 100),
            new BuffDefinition("Focus", [Mod(Stat.CritChance, ModifierType.Flat, 10), Mod(Stat.CritDamage, ModifierType.PercentAdd, 0.25f)], 360),
            new BuffDefinition("Slowed", [Mod(Stat.Speed, ModifierType.PercentMult, -0.30f)], 45),
            new BuffDefinition("Blessing", [Mod(Stat.MaxHealth, ModifierType.PercentAdd, 0.15f), Mod(Stat.Defense, ModifierType.PercentAdd, 0.10f)], 600),
            new BuffDefinition("Weakened", [Mod(Stat.Attack, ModifierType.PercentMult, -0.20f)], 50),
            new BuffDefinition("Bloodlust", [Mod(Stat.Attack, ModifierType.Flat, 6), Mod(Stat.Speed, ModifierType.Flat, 10), Mod(Stat.Defense, ModifierType.PercentAdd, -0.15f)], 75),
            new BuffDefinition("Inspired", [Mod(Stat.CritChance, ModifierType.PercentAdd, 0.30f), new Modifier(Stat.Attack, ModifierType.Flat, 4, 250)], 420),
        };

        var units = new UnitTemplate[size];
        for (int u = 0; u < size; u++)
        {
            var baseStats = new float[]
            {
                random.Next(100, 501), random.Next(10, 61), random.Next(5, 41),
                random.Next(80, 141), random.Next(5, 26), random.Next(150, 201),
            };
            var gear = new Item[EquipmentSlots];
            for (int slot = 0; slot < EquipmentSlots; slot++)
                if (random.Next(5) > 0) gear[slot] = catalog[slot][random.Next(12)];
            units[u] = new UnitTemplate(baseStats, gear);
        }

        var events = new List<GameEvent>[Frames];
        for (int f = 0; f < Frames; f++) events[f] = new List<GameEvent>();

        // The battle is already going: every unit starts with 0 to 3 buffs.
        for (int u = 0; u < size; u++)
            for (int b = random.Next(4); b > 0; b--)
                events[0].Add(new GameEvent(u, buffs[random.Next(buffs.Length)], 0, null));

        for (int f = 1; f < Frames; f++)
        {
            // About one unit in 150 gets hit by a buff or debuff each frame...
            for (int i = 0; i < size / 150 + 1; i++)
                events[f].Add(new GameEvent(random.Next(size), buffs[random.Next(buffs.Length)], 0, null));
            // ...and one in 600 swaps a piece of equipment (or drops it).
            for (int i = 0; i < size / 600 + 1; i++)
            {
                int slot = random.Next(EquipmentSlots);
                var item = random.Next(8) == 0 ? null : catalog[slot][random.Next(12)];
                events[f].Add(new GameEvent(random.Next(size), null, slot, item));
            }
            // Every second, a commander's shout buffs a whole squad of 40.
            if (f % 60 == 30)
            {
                int first = random.Next(Math.Max(1, size - 40));
                for (int u = first; u < Math.Min(size, first + 40); u++)
                    events[f].Add(new GameEvent(u, buffs[0], 0, null));
            }
        }

        return new Scenario { Units = units, EventsByFrame = events.Select(e => e.ToArray()).ToArray() };
    }

    public static BattleReport Execute(Scenario scenario)
    {
        var units = new Unit[scenario.Units.Length];
        for (int i = 0; i < units.Length; i++)
            units[i] = new Unit(scenario.Units[i].BaseStats, scenario.Units[i].Gear);

        long travelled = 0, damageRolled = 0, checksum = 0;
        int eventCount = 0;
        for (int frame = 0; frame < Frames; frame++)
        {
            foreach (var e in scenario.EventsByFrame[frame])
            {
                if (e.Buff != null) units[e.Unit].ApplyBuff(e.Buff, frame);
                else units[e.Unit].Equip(e.Slot, e.Item);
                eventCount++;
            }

            // The stats system runs once per frame, before anything reads the stats.
            foreach (var unit in units)
                unit.UpdateStats(frame);

            // Movement and combat read the stats of every unit, every frame.
            foreach (var unit in units)
            {
                travelled += unit.Get(Stat.Speed);
                damageRolled += unit.Get(Stat.Attack) * (100 + unit.Get(Stat.CritChance) * unit.Get(Stat.CritDamage) / 100) / 100;
            }

            if (frame % SampleEvery == SampleEvery - 1)
            {
                for (int i = 0; i < units.Length; i++)
                    for (int s = 0; s < StatCount; s++)
                        checksum += (long)units[i].Get((Stat)s) * (i % 13 + s + 1);
            }
        }

        return new BattleReport(units.Length, Frames, eventCount, travelled, damageRolled, checksum);
    }

    public static string Describe(BattleReport r) =>
        $"{r.Units} units, {r.Frames} frames, {r.Events} stat events: travelled {r.Travelled}, " +
        $"damage rolled {r.DamageRolled}, stats checksum {r.Checksum}";
}
