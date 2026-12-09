// The harness builds the test data and calls your Solution. It's identical for every level,
// so the timings compare like with like. Setup is not timed; Execute is.

// Usage of one meter over the whole export.
public sealed record MeterTotal(string Meter, int Lines, long Quantity);

// What the billing job needs from the export: how many usage lines it read, and the totals per meter.
public sealed record UsageSummary(int Lines, List<MeterTotal> Meters);

public static class Harness
{
    static readonly string[] Meters = ["compute", "storage", "egress", "requests", "gpu", "backup", "dns", "functions"];
    static readonly string[] Regions = ["eu-west", "eu-north", "us-east", "us-west", "ap-south", "ap-east"];

    // size = number of usage lines in the export. The export is a UTF-8 text file:
    //
    //   timestamp,account,meter,region,quantity
    //   2024-03-01T00:00:03Z,acct-004211,compute,eu-west,1532
    //   2024-03-01T00:00:03Z,acct-017730,storage,us-east,88
    //   ...
    //
    // Lines end with '\n' (the last one too). Quantities are whole units (CPU-seconds, MB, requests).
    public static byte[] Setup(int size)
    {
        var random = new Random(42);
        var text = new StringBuilder(size * 56);
        text.Append("timestamp,account,meter,region,quantity\n");

        var time = new DateTime(2024, 3, 1, 0, 0, 0, DateTimeKind.Utc);
        for (int i = 0; i < size; i++)
        {
            if (random.Next(4) == 0) time = time.AddSeconds(random.Next(1, 4));

            // Compute and storage dominate; the other meters are rarer.
            int m = random.Next(20);
            string meter = Meters[m < 7 ? 0 : m < 12 ? 1 : m < 15 ? 2 : m - 12];
            long quantity = random.Next(10) == 0 ? random.Next(10_000, 2_000_000) : random.Next(1, 5_000);

            text.Append(time.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture))
                .Append(",acct-").Append(random.Next(50_000).ToString("D6", CultureInfo.InvariantCulture))
                .Append(',').Append(meter)
                .Append(',').Append(Regions[random.Next(Regions.Length)])
                .Append(',').Append(quantity)
                .Append('\n');
        }

        return Encoding.UTF8.GetBytes(text.ToString());
    }

    // The solution only ever sees a Stream of the file's bytes, exactly as if it were reading
    // File.OpenRead(path). (The bytes are already in memory here because the browser has no file system.)
    public static UsageSummary Execute(byte[] export)
    {
        using var file = new MemoryStream(export, writable: false);
        return Solution.Summarize(file);
    }

    public static string Describe(UsageSummary summary)
    {
        var meters = summary.Meters.OrderBy(m => m.Meter, StringComparer.Ordinal).ToList();
        long checksum = 0;
        for (int i = 0; i < meters.Count; i++)
            checksum += meters[i].Quantity * (i + 1) + meters[i].Lines;

        return $"{summary.Lines} lines: " +
               string.Join(", ", meters.Select(m => $"{m.Meter} {m.Lines}/{m.Quantity}")) +
               $", checksum {checksum}";
    }
}
