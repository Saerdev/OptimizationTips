// A unit's final stats: base stats, plus whatever its equipment and active buffs add.
public sealed class Unit
{
    sealed class ActiveBuff
    {
        public BuffDefinition Definition;
        public int ExpiresAt; // the first frame it's no longer active
    }

    readonly float[] baseStats;
    readonly Item[] equipment = new Item[Harness.EquipmentSlots];
    readonly List<ActiveBuff> buffs = new();
    readonly int[] current = new int[Harness.StatCount];

    // The dirty flag: "an input changed since the stats were last computed". It starts out true
    // so the first UpdateStats computes them. nextExpiry is the earliest frame one of the buffs
    // runs out: the passage of time is an input too.
    bool dirty = true;
    int nextExpiry = int.MaxValue;

    // One scratch buffer for every unit: the stats system runs on one thread, one unit at a time.
    static Modifier[] scratch = new Modifier[32];

    public Unit(float[] baseStats, Item[] gear)
    {
        this.baseStats = baseStats;
        gear.CopyTo(equipment, 0);
    }

    public int Get(Stat stat) => current[(int)stat];

    // Every way of changing an input goes through a method that sets the flag.
    public void Equip(int slot, Item item)
    {
        equipment[slot] = item;
        dirty = true;
    }

    public void ApplyBuff(BuffDefinition buff, int frame)
    {
        int expiresAt = frame + buff.DurationFrames;
        dirty = true;
        for (int i = 0; i < buffs.Count; i++)
        {
            if (buffs[i].Definition == buff)
            {
                // A refresh can move the earliest expiry later, so work it out again.
                buffs[i].ExpiresAt = expiresAt;
                nextExpiry = int.MaxValue;
                foreach (var b in buffs) nextExpiry = Math.Min(nextExpiry, b.ExpiresAt);
                return;
            }
        }
        buffs.Add(new ActiveBuff { Definition = buff, ExpiresAt = expiresAt });
        nextExpiry = Math.Min(nextExpiry, expiresAt);
    }

    // Still called once per frame, but almost always it returns after two comparisons.
    public void UpdateStats(int frame)
    {
        if (frame >= nextExpiry)
        {
            // Drop expired buffs, keeping the others in order (the order breaks ties between modifiers).
            int kept = 0;
            nextExpiry = int.MaxValue;
            for (int i = 0; i < buffs.Count; i++)
            {
                if (buffs[i].ExpiresAt <= frame) continue;
                nextExpiry = Math.Min(nextExpiry, buffs[i].ExpiresAt);
                buffs[kept++] = buffs[i];
            }
            buffs.RemoveRange(kept, buffs.Count - kept);
            dirty = true;
        }

        if (!dirty) return;
        dirty = false;
        Recalculate();
    }

    // Exactly the calculation from level 2, now only run when something changed.
    void Recalculate()
    {
        for (int s = 0; s < Harness.StatCount; s++)
        {
            var stat = (Stat)s;

            int count = 0;
            foreach (var item in equipment)
            {
                if (item == null) continue;
                foreach (var mod in item.Modifiers)
                    if (mod.Stat == stat) Add(ref count, mod);
            }
            foreach (var buff in buffs)
                foreach (var mod in buff.Definition.Modifiers)
                    if (mod.Stat == stat) Add(ref count, mod);

            for (int i = 1; i < count; i++)
            {
                var mod = scratch[i];
                int j = i - 1;
                while (j >= 0 && scratch[j].Order > mod.Order) { scratch[j + 1] = scratch[j]; j--; }
                scratch[j + 1] = mod;
            }

            current[s] = (int)MathF.Round(Calculate(baseStats[s], scratch, count));
        }
    }

    static void Add(ref int count, Modifier mod)
    {
        if (count == scratch.Length) Array.Resize(ref scratch, count * 2);
        scratch[count++] = mod;
    }

    static float Calculate(float baseValue, Modifier[] modifiers, int count)
    {
        float value = baseValue;
        float percentSum = 0;
        for (int i = 0; i < count; i++)
        {
            var mod = modifiers[i];
            switch (mod.Type)
            {
                case ModifierType.Flat:
                    value += mod.Value;
                    break;
                case ModifierType.PercentAdd:
                    percentSum += mod.Value;
                    if (i + 1 == count || modifiers[i + 1].Type != ModifierType.PercentAdd)
                    {
                        value *= 1 + percentSum;
                        percentSum = 0;
                    }
                    break;
                case ModifierType.PercentMult:
                    value *= 1 + mod.Value;
                    break;
            }
        }
        return value;
    }
}
