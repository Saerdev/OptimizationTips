public static class Solution
{
    // The running totals for one meter, updated as each line is read.
    sealed class Running
    {
        public int Lines;
        public long Quantity;
    }

    public static UsageSummary Summarize(Stream file)
    {
        var totals = new Dictionary<string, Running>();
        int count = 0;

        using var reader = new StreamReader(file, Encoding.UTF8);
        reader.ReadLine(); // the header

        // One line at a time: once a line has been added to the totals, nothing refers to it any more.
        string line;
        while ((line = reader.ReadLine()) != null)
        {
            if (line.Length == 0) continue;

            // timestamp,account,meter,region,quantity
            var fields = line.Split(',');
            if (!totals.TryGetValue(fields[2], out var running))
                totals.Add(fields[2], running = new Running());
            running.Lines++;
            running.Quantity += long.Parse(fields[4], CultureInfo.InvariantCulture);
            count++;
        }

        var meters = totals.Select(t => new MeterTotal(t.Key, t.Value.Lines, t.Value.Quantity)).ToList();
        return new UsageSummary(count, meters);
    }
}
