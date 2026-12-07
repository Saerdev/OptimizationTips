public static class Solution
{
    public static ImportReport ImportStockCounts(string[] lines, ImportLog log)
    {
        var report = new ImportReport();

        for (int i = 0; i < lines.Length; i++)
        {
            int lineNumber = i + 2; // line 1 of the file is the header

            if (!TryReadRow(lines[i], out int productId, out int quantity))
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

    // The "Try" pattern, like int.TryParse: return false for bad input instead of throwing.
    static bool TryReadRow(ReadOnlySpan<char> line, out int productId, out int quantity)
    {
        productId = 0;
        quantity = 0;

        // A span is a view into the existing string: slicing it copies nothing.
        int comma = line.IndexOf(',');
        if (comma < 0) return false;
        ReadOnlySpan<char> idField = line[..comma];
        ReadOnlySpan<char> rest = line[(comma + 1)..];

        comma = rest.IndexOf(','); // skip the location column, we don't need it
        if (comma < 0) return false; // the quantity column is missing
        rest = rest[(comma + 1)..];

        comma = rest.IndexOf(','); // ignore any extra columns, like Split did
        ReadOnlySpan<char> quantityField = comma < 0 ? rest : rest[..comma];

        // The span overloads of TryParse read the characters in place: no substring per field.
        return int.TryParse(idField, NumberStyles.Integer, CultureInfo.InvariantCulture, out productId)
            && int.TryParse(quantityField, NumberStyles.Integer, CultureInfo.InvariantCulture, out quantity);
    }
}
