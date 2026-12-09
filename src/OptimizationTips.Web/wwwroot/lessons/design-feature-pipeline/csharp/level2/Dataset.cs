// Rows are still dictionaries, but there are no intermediate datasets anymore: one Row is
// loaded from the table, transformed in place by every step, written to the output and then
// reused for the next row.
public sealed class Row
{
    public Dictionary<string, double> Numbers { get; } = [];
    public Dictionary<string, string> Categories { get; } = [];

    // Replace the contents with row r of the table.
    public void Load(RawTable table, int r)
    {
        Numbers.Clear();
        Categories.Clear();
        for (int c = 0; c < table.NumericNames.Length; c++)
            Numbers[table.NumericNames[c]] = table.Numeric[c][r];
        for (int c = 0; c < table.CategoricalNames.Length; c++)
            Categories[table.CategoricalNames[c]] = table.Categorical[c][r];
    }

    // Write the requested columns, in that order, into the output starting at offset.
    public void WriteTo(string[] columns, double[] output, int offset)
    {
        for (int c = 0; c < columns.Length; c++)
            output[offset + c] = Numbers[columns[c]];
    }
}
