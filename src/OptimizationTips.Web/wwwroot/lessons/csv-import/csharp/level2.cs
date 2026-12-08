public static class Solution
{
    public static ImportResult Import(string csv)
    {
        // Running totals per currency, filled in as we go: no list of parsed rows.
        var totals = new Dictionary<string, (int Payments, decimal Amount)>(StringComparer.Ordinal);

        // A view of the same dictionary that accepts a ReadOnlySpan<char> as the key,
        // so a currency code can be looked up without first turning it into a string.
        var totalsBySpan = totals.GetAlternateLookup<ReadOnlySpan<char>>();

        int rows = 0;
        ReadOnlySpan<char> rest = csv;
        NextLine(ref rest); // skip the header

        while (!rest.IsEmpty)
        {
            ReadOnlySpan<char> line = NextLine(ref rest); // a view into the export: no copy
            if (line.IsEmpty) continue;
            rows++;

            // orderId,customerId,currency,amount,status
            ReadOnlySpan<char> fields = line;
            NextField(ref fields);                        // orderId: not needed
            NextField(ref fields);                        // customerId: not needed
            ReadOnlySpan<char> currency = NextField(ref fields);
            decimal amount = decimal.Parse(NextField(ref fields), CultureInfo.InvariantCulture);
            ReadOnlySpan<char> status = NextField(ref fields);

            if (!status.SequenceEqual("settled")) continue;

            // One hash lookup. A string is allocated only the first time a currency is seen.
            ref var total = ref CollectionsMarshal.GetValueRefOrAddDefault(totalsBySpan, currency, out _);
            total.Payments++;
            total.Amount += amount;
        }

        var settled = new List<CurrencyTotal>(totals.Count);
        foreach (var (currency, total) in totals)
            settled.Add(new CurrencyTotal(currency, total.Payments, (long)(total.Amount * 100)));
        return new ImportResult(rows, settled);
    }

    // Returns everything up to the next '\n' and moves `rest` past it.
    static ReadOnlySpan<char> NextLine(ref ReadOnlySpan<char> rest)
    {
        int end = rest.IndexOf('\n');
        if (end < 0) end = rest.Length;
        var line = rest.Slice(0, end);
        rest = end < rest.Length ? rest.Slice(end + 1) : default;
        return line;
    }

    // Returns everything up to the next ',' and moves `rest` past it.
    static ReadOnlySpan<char> NextField(ref ReadOnlySpan<char> rest)
    {
        int end = rest.IndexOf(',');
        if (end < 0) end = rest.Length;
        var field = rest.Slice(0, end);
        rest = end < rest.Length ? rest.Slice(end + 1) : default;
        return field;
    }
}
