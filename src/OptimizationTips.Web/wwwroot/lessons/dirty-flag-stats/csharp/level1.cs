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

    public Unit(float[] baseStats, Item[] gear)
    {
        this.baseStats = baseStats;
        gear.CopyTo(equipment, 0);
    }

    public int Get(Stat stat) => current[(int)stat];

    public void Equip(int slot, Item item) => equipment[slot] = item;

    // Applying a buff the unit already has refreshes its duration.
    public void ApplyBuff(BuffDefinition buff, int frame)
    {
        var existing = buffs.FirstOrDefault(b => b.Definition == buff);
        if (existing != null)
            existing.ExpiresAt = frame + buff.DurationFrames;
        else
            buffs.Add(new ActiveBuff { Definition = buff, ExpiresAt = frame + buff.DurationFrames });
    }

    // Called once per frame by the stats system.
    public void UpdateStats(int frame)
    {
        buffs.RemoveAll(b => b.ExpiresAt <= frame);

        var modifiers = equipment
            .Where(item => item != null)
            .SelectMany(item => item.Modifiers)
            .Concat(buffs.SelectMany(b => b.Definition.Modifiers));

        foreach (var stat in Enum.GetValues<Stat>())
        {
            var applicable = modifiers.Where(m => m.Stat == stat).OrderBy(m => m.Order).ToList();
            current[(int)stat] = (int)MathF.Round(Calculate(baseStats[(int)stat], applicable));
        }
    }

    // Modifiers arrive sorted by Order. Consecutive additive percentages are summed before
    // they're applied, so +10% and +20% make +30%, not +32%.
    static float Calculate(float baseValue, List<Modifier> modifiers)
    {
        float value = baseValue;
        float percentSum = 0;
        for (int i = 0; i < modifiers.Count; i++)
        {
            var mod = modifiers[i];
            switch (mod.Type)
            {
                case ModifierType.Flat:
                    value += mod.Value;
                    break;
                case ModifierType.PercentAdd:
                    percentSum += mod.Value;
                    if (i + 1 == modifiers.Count || modifiers[i + 1].Type != ModifierType.PercentAdd)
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
