// The same transformers, but each one changes a single row in place. The pipeline streams
// the table through all of them, one row at a time.
public interface ITransformer
{
    void Apply(Row row);
}

public sealed class MeanImputer(string[] columns, double[] values) : ITransformer
{
    public void Apply(Row row)
    {
        for (int c = 0; c < columns.Length; c++)
            if (double.IsNaN(row.Numbers[columns[c]])) row.Numbers[columns[c]] = values[c];
    }
}

public sealed class Clipper(string[] columns, double[] low, double[] high) : ITransformer
{
    public void Apply(Row row)
    {
        for (int c = 0; c < columns.Length; c++)
            row.Numbers[columns[c]] = Math.Clamp(row.Numbers[columns[c]], low[c], high[c]);
    }
}

public sealed class StandardScaler(string[] columns, double[] mean, double[] std) : ITransformer
{
    public void Apply(Row row)
    {
        for (int c = 0; c < columns.Length; c++)
            row.Numbers[columns[c]] = (row.Numbers[columns[c]] - mean[c]) / std[c];
    }
}

public sealed class OneHotEncoder(string[] columns, string[][] categories) : ITransformer
{
    readonly string[][] names = [.. columns.Select((c, i) => categories[i].Select(k => $"{c}={k}").ToArray())];

    public void Apply(Row row)
    {
        for (int c = 0; c < columns.Length; c++)
        {
            string value = row.Categories[columns[c]];
            for (int k = 0; k < categories[c].Length; k++)
                row.Numbers[names[c][k]] = value == categories[c][k] ? 1.0 : 0.0;
            row.Categories.Remove(columns[c]);
        }
    }
}

public sealed class InteractionFeatures((string Left, string Right)[] pairs) : ITransformer
{
    readonly string[] names = [.. pairs.Select(p => $"{p.Left}*{p.Right}")];

    public void Apply(Row row)
    {
        for (int p = 0; p < pairs.Length; p++)
            row.Numbers[names[p]] = row.Numbers[pairs[p].Left] * row.Numbers[pairs[p].Right];
    }
}

public sealed class Pipeline(IReadOnlyList<ITransformer> steps)
{
    // One pass over the table: load a row, run every step on it, write it out.
    public FeatureMatrix Transform(RawTable table, string[] columns)
    {
        var values = new double[table.RowCount * columns.Length];
        var row = new Row();
        for (int r = 0; r < table.RowCount; r++)
        {
            row.Load(table, r);
            foreach (var step in steps) step.Apply(row);
            row.WriteTo(columns, values, r * columns.Length);
        }
        return new FeatureMatrix(columns, values);
    }
}

public static class FeaturePipeline
{
    public static Pipeline Build(RawTable table, FittedPipeline fitted) => new(
    [
        new MeanImputer(table.NumericNames, fitted.ImputeValues),
        new Clipper(table.NumericNames, fitted.ClipLow, fitted.ClipHigh),
        new StandardScaler(table.NumericNames, fitted.ScaleMean, fitted.ScaleStd),
        new OneHotEncoder(table.CategoricalNames, fitted.Categories),
        new InteractionFeatures(fitted.Interactions),
    ]);

    public static FeatureMatrix Run(RawTable table, FittedPipeline fitted, string[] modelColumns) =>
        Build(table, fitted).Transform(table, modelColumns);
}
