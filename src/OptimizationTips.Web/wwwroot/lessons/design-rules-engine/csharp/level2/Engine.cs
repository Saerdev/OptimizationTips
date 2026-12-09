public static class RuleEngine
{
    public static int[] Screen(List<Transaction> records, RuleDefinition[] definitions)
    {
        // Compile once per batch (in a real service: once per rule-set version).
        Func<Transaction, bool>[] rules = [.. definitions.Select(d => RuleFactory.Build(d.When).Compile())];

        var matched = new int[records.Count];
        for (int i = 0; i < records.Count; i++)
        {
            var record = records[i];
            matched[i] = -1;
            for (int r = 0; r < rules.Length; r++)
            {
                if (rules[r](record))
                {
                    matched[i] = r;
                    break;
                }
            }
        }
        return matched;
    }
}
