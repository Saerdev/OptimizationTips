public static class RuleEngine
{
    // Returns, for each record, the index of the first rule that matches it, or -1.
    public static int[] Screen<T>(List<T> records, RuleDefinition[] definitions)
    {
        IRule[] rules = [.. definitions.Select(d => RuleFactory.Build(d.When))];

        var matched = new int[records.Count];
        for (int i = 0; i < records.Count; i++)
        {
            matched[i] = -1;
            for (int r = 0; r < rules.Length; r++)
            {
                if (rules[r].IsSatisfiedBy(records[i]))
                {
                    matched[i] = r;
                    break;
                }
            }
        }
        return matched;
    }
}
