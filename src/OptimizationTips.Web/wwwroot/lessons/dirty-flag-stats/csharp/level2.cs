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

    // One scratch buffer for every unit: the stats system runs on one thread, one unit at a time.
    static Modifier[] scratch = new Modifier[32];

    public Unit(float[] baseStats, Item[] gear)
    {
        this.baseStats = baseStats;
        gear.CopyTo(equipment, 0);
    }

    public int Get(Stat stat) => current[(int)stat];

    public void Equip(int slot, Item item) => equipment[slot] = item;

    public void ApplyBuff(BuffDefinition buff, int frame)
    {
        for (int i = 0; i < buffs.Count; i++)
        {
            if (buffs[i].Definition == buff)
            {
                buffs[i].ExpiresAt = frame + buff.DurationFrames;
                return;
            }
        }
        buffs.Add(new ActiveBuff { Definition = buff, ExpiresAt = frame + buff.DurationFrames });
    }

    // Still called, and still recomputing everything, once per frame. But with plain loops:
    // no iterators, no closures, no lists, no sort allocations.
    public void UpdateStats(int frame)
    {
        // Drop expired buffs, keeping the others in order (the order breaks ties between modifiers).
        int kept = 0;
        for (int i = 0; i < buffs.Count; i++)
            if (buffs[i].ExpiresAt > frame) buffs[kept++] = buffs[i];
        if (kept < buffs.Count) buffs.RemoveRange(kept, buffs.Count - kept);

        for (int s = 0; s < Harness.StatCount; s++)
        {
            var stat = (Stat)s;

            // Gather this stat's modifiers in the same order as before: equipment by slot, then buffs.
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

            // Insertion sort by Order: stable like OrderBy, and the fastest sort there is for a
            // handful of items that are usually in order already.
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
