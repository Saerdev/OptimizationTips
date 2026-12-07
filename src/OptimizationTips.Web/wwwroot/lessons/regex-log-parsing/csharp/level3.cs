public static class Solution
{
    const string IsoFormat = "yyyy-MM-dd'T'HH:mm:ss.fff'Z'";

    public static Dictionary<string, int> CountErrorsByService(string[] lines, DateTimeOffset from, DateTimeOffset to)
    {
        // Fixed-width ISO-8601 UTC timestamps sort the same way as text and as time, so format the
        // window bounds once and compare characters instead of parsing every timestamp.
        string fromText = from.UtcDateTime.ToString(IsoFormat, CultureInfo.InvariantCulture);
        string toText = to.UtcDateTime.ToString(IsoFormat, CultureInfo.InvariantCulture);

        var counts = new Dictionary<string, int>();
        // Lets us look up a ReadOnlySpan<char> without first turning it into a string.
        var countsBySpan = counts.GetAlternateLookup<ReadOnlySpan<char>>();

        foreach (string line in lines)
        {
            ReadOnlySpan<char> span = line;

            // "2024-03-15T10:23:45.123Z ERROR [PaymentService] Timeout calling bank API"
            //  0                      24     31
            int space = span.IndexOf(' ');
            if (space != fromText.Length)
                continue; // not a timestamped line (e.g. a stack trace)

            ReadOnlySpan<char> rest = span.Slice(space + 1);
            if (!rest.StartsWith("ERROR ["))
                continue; // the 95% case: rejected after comparing a few characters

            ReadOnlySpan<char> timestamp = span.Slice(0, space);
            if (timestamp.SequenceCompareTo(fromText) < 0 || timestamp.SequenceCompareTo(toText) >= 0)
                continue;

            rest = rest.Slice("ERROR [".Length);
            int end = rest.IndexOf(']');
            if (end < 0)
                continue;

            // Only allocates a string the first time a service is seen.
            CollectionsMarshal.GetValueRefOrAddDefault(countsBySpan, rest.Slice(0, end), out _)++;
        }

        return counts;
    }
}
