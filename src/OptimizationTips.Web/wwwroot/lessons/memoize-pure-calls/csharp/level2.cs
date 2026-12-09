public static class Solution
{
    public static long[] QuoteShipping(List<CartLine> lines, RateEngine rates)
    {
        // The quote only depends on (zone, bracket, service), and the same few hundred combinations
        // come up again and again. Remember each answer for the rest of this run.
        var cache = new Dictionary<string, long>();

        var quotes = new long[lines.Count];
        for (int i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            int bracket = RateEngine.BracketFor(line.WeightGrams);

            string key = $"{line.Zone}|{bracket}|{line.Service}";
            if (!cache.TryGetValue(key, out long cents))
            {
                cents = rates.QuoteCents(line.Zone, bracket, line.Service);
                cache.Add(key, cents);
            }
            quotes[i] = cents;
        }
        return quotes;
    }
}
