public static class Solution
{
    public static ImportReport ImportStockCounts(string[] lines, ImportLog log)
    {
        var report = new ImportReport();

        for (int i = 0; i < lines.Length; i++)
        {
            int lineNumber = i + 2; // line 1 of the file is the header

            try
            {
                var (productId, quantity) = ParseRow(lines[i], lineNumber);

                report.ImportedRows++;
                report.TotalQuantity += quantity;
                report.Checksum += (long)productId * (lineNumber % 7 + 1) + quantity;
            }
            catch (InvalidDataException ex)
            {
                // "Always log exceptions." The logger writes the message *and* the stack trace.
                log.Warning($"Skipping line {lineNumber}", ex);
                report.RejectedLines.Add(lineNumber);
            }
        }

        return report;
    }

    static (int ProductId, int Quantity) ParseRow(string line, int lineNumber)
    {
        try
        {
            string[] parts = line.Split(',');
            int productId = int.Parse(parts[0], CultureInfo.InvariantCulture);
            int quantity = int.Parse(parts[2], CultureInfo.InvariantCulture); // throws on "N/A", "12.5", ...
            return (productId, quantity);
        }
        // Every bad row throws, then gets wrapped in a friendlier exception and thrown again:
        // two stack traces captured, two searches for a handler, on a third of all rows.
        catch (Exception ex) when (ex is FormatException or IndexOutOfRangeException or OverflowException)
        {
            throw new InvalidDataException($"Could not read row '{line}' (line {lineNumber})", ex);
        }
    }
}
