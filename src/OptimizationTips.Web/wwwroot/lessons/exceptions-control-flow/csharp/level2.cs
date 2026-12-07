public static class Solution
{
    public static ImportReport ImportStockCounts(string[] lines, ImportLog log)
    {
        var report = new ImportReport();

        for (int i = 0; i < lines.Length; i++)
        {
            int lineNumber = i + 2; // line 1 of the file is the header
            string[] parts = lines[i].Split(',');

            // A bad row is an expected outcome, so check for it instead of waiting for a throw.
            // TryParse returns false for "N/A", "12.5", "" and numbers too big for an int.
            if (parts.Length < 3 ||
                !int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int productId) ||
                !int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int quantity))
            {
                report.RejectedLines.Add(lineNumber);
                log.Warning($"Line {lineNumber}: could not read row '{lines[i]}'");
                continue;
            }

            report.ImportedRows++;
            report.TotalQuantity += quantity;
            report.Checksum += (long)productId * (lineNumber % 7 + 1) + quantity;
        }

        return report;
    }
}
