// The harness builds the test data and calls your Solution. It's identical for every level,
// so the timings compare like with like. Setup is not timed; Execute is.

public sealed class ImportReport
{
    public int ImportedRows { get; set; }
    public long TotalQuantity { get; set; }
    public long Checksum { get; set; } // lets the harness check every level read the same values
    public List<int> RejectedLines { get; } = [];
    public int Warnings { get; set; } // set by the harness from the log
}

// Stands in for ILogger: a warning with an exception is rendered with its stack trace, which is
// what console, file and most cloud logging providers do.
public sealed class ImportLog
{
    public List<string> Entries { get; } = [];

    public void Warning(string message, Exception exception = null) =>
        Entries.Add(exception is null ? message : message + Environment.NewLine + exception);
}

public static class Harness
{
    static readonly string[] Locations = ["WH-1", "WH-2", "STORE-04", "STORE-11", "RETURNS"];

    // Things people really type into spreadsheets.
    static readonly string[] BadQuantities = ["N/A", "", "12.5", "\"1,200\"", "TBD", "  ", "seven", "99999999999", "-"];

    // size = number of lines in the uploaded file (the header is already stripped).
    // Format: productId,location,quantity. About a third of the lines are malformed.
    public static string[] Setup(int size)
    {
        var random = new Random(42);
        var lines = new string[size];
        for (int i = 0; i < size; i++)
        {
            int productId = random.Next(1000, 100_000);
            string location = Locations[random.Next(Locations.Length)];
            int roll = random.Next(100);

            lines[i] = roll switch
            {
                < 67 => $"{productId},{location},{random.Next(0, 500)}",
                < 72 => $"{productId},{location}", // the quantity column is missing
                _ => $"{productId},{location},{BadQuantities[random.Next(BadQuantities.Length)]}",
            };
        }
        return lines;
    }

    public static ImportReport Execute(string[] lines)
    {
        var log = new ImportLog();
        var report = Solution.ImportStockCounts(lines, log);
        report.Warnings = log.Entries.Count;
        return report;
    }

    public static string Describe(ImportReport report)
    {
        var rejected = report.RejectedLines;
        long rejectedSum = 0;
        for (int i = 0; i < rejected.Count; i++)
            rejectedSum += (long)rejected[i] * (i % 7 + 1);

        return $"{report.ImportedRows} imported, {rejected.Count} rejected, {report.Warnings} warnings logged, total quantity {report.TotalQuantity}, " +
               $"checksum {report.Checksum}, rejected lines: {string.Join(" ", rejected.Take(5))} ... {rejected[^1]} (weighted sum {rejectedSum})";
    }
}
