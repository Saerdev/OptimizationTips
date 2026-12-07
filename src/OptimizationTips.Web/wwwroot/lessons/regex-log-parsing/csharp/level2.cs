public static class Solution
{
    // Built once, reused for every line (and every call). Regex instances are thread-safe.
    static readonly Regex LogLine = new(@"^(\S+) (\w+) \[(\w+)\]");

    public static Dictionary<string, int> CountErrorsByService(string[] lines, DateTimeOffset from, DateTimeOffset to)
    {
        var counts = new Dictionary<string, int>();

        foreach (var line in lines)
        {
            var match = LogLine.Match(line);
            if (!match.Success)
                continue;

            // Cheapest test first: 95% of lines aren't errors, so don't parse their timestamps.
            if (!match.Groups[2].ValueSpan.SequenceEqual("ERROR"))
                continue;

            var timestamp = DateTimeOffset.Parse(match.Groups[1].ValueSpan, CultureInfo.InvariantCulture);
            if (timestamp < from || timestamp >= to)
                continue;

            var service = match.Groups[3].Value;
            counts[service] = counts.GetValueOrDefault(service) + 1;
        }

        return counts;
    }
}
