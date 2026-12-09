public static class Solution
{
    const int Services = 4; // ServiceLevel has four values
    const long NotQuoted = -1;

    public static long[] QuoteShipping(List<CartLine> lines, RateEngine rates)
    {
        // Every possible key is a small integer: zone, bracket and service packed into one index.
        // 12 x 14 x 4 = 672 slots, filled in the first time each one is needed.
        var table = new long[RateEngine.Zones * RateEngine.Brackets * Services];
        Array.Fill(table, NotQuoted);

        var quotes = new long[lines.Count];
        for (int i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            int bracket = RateEngine.BracketFor(line.WeightGrams);
            if ((uint)(line.Zone - 1) >= RateEngine.Zones || (uint)line.Service >= Services)
                throw new ArgumentOutOfRangeException(nameof(lines), $"Cart line {i} has zone {line.Zone}, service {line.Service}.");

            int slot = ((line.Zone - 1) * RateEngine.Brackets + (bracket - 1)) * Services + (int)line.Service;
            long cents = table[slot];
            if (cents == NotQuoted)
                table[slot] = cents = rates.QuoteCents(line.Zone, bracket, line.Service);
            quotes[i] = cents;
        }
        return quotes;
    }
}
