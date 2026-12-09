public static class Solution
{
    // One line of the export, parsed.
    sealed record UsageRecord(DateTime Timestamp, string Account, string Meter, string Region, long Quantity);

    public static UsageSummary Summarize(Stream file)
    {
        // Read the whole export as text, split it into lines, and skip the header.
        using var reader = new StreamReader(file, Encoding.UTF8);
        var text = reader.ReadToEnd();
        var lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries);

        var records = new List<UsageRecord>();
        foreach (var line in lines.Skip(1))
        {
            // timestamp,account,meter,region,quantity
            var fields = line.Split(',');
            records.Add(new UsageRecord(
                DateTime.Parse(fields[0], CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal),
                fields[1],
                fields[2],
                fields[3],
                long.Parse(fields[4], CultureInfo.InvariantCulture)));
        }

        var meters = records
            .GroupBy(r => r.Meter)
            .Select(g => new MeterTotal(g.Key, g.Count(), g.Sum(r => r.Quantity)))
            .ToList();

        return new UsageSummary(records.Count, meters);
    }
}
