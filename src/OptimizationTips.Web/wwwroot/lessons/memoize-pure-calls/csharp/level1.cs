public static class Solution
{
    // Shipping for every cart line, in the same order as the lines.
    public static long[] QuoteShipping(List<CartLine> lines, RateEngine rates)
    {
        var quotes = new long[lines.Count];
        for (int i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            int bracket = RateEngine.BracketFor(line.WeightGrams);
            quotes[i] = rates.QuoteCents(line.Zone, bracket, line.Service);
        }
        return quotes;
    }
}
