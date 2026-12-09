// A small DataFrame: a dataset is a list of rows, and a row maps column names to values.
// Every transformer takes a dataset and returns a new one, so steps can be chained, reordered
// and tested in isolation, and nothing ever changes a dataset someone else still holds.
public sealed class Row
{
    public Dictionary<string, double> Numbers { get; }
    public Dictionary<string, string> Categories { get; }

    public Row(Dictionary<string, double> numbers, Dictionary<string, string> categories)
    {
        Numbers = numbers;
        Categories = categories;
    }

    public Row Clone() => new(new Dictionary<string, double>(Numbers), new Dictionary<string, string>(Categories));
}

public sealed class Dataset(List<Row> rows)
{
    public List<Row> Rows { get; } = rows;

    public static Dataset FromTable(RawTable table)
    {
        var rows = new List<Row>(table.RowCount);
        for (int r = 0; r < table.RowCount; r++)
        {
            var numbers = new Dictionary<string, double>();
            for (int c = 0; c < table.NumericNames.Length; c++)
                numbers[table.NumericNames[c]] = table.Numeric[c][r];
            var categories = new Dictionary<string, string>();
            for (int c = 0; c < table.CategoricalNames.Length; c++)
                categories[table.CategoricalNames[c]] = table.Categorical[c][r];
            rows.Add(new Row(numbers, categories));
        }
        return new Dataset(rows);
    }

    // The model's input: the requested columns, in that order, one row after the other.
    public FeatureMatrix ToMatrix(string[] columns)
    {
        var values = new double[Rows.Count * columns.Length];
        for (int r = 0; r < Rows.Count; r++)
            for (int c = 0; c < columns.Length; c++)
                values[r * columns.Length + c] = Rows[r].Numbers[columns[c]];
        return new FeatureMatrix(columns, values);
    }
}
