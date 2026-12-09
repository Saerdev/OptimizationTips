// scikit-learn style transformers: each one is fitted already (its statistics are passed in)
// and Transform returns a new dataset. A Pipeline runs them in order.
public interface ITransformer
{
    Dataset Transform(Dataset data);
}

// Missing numbers (NaN) become the column's mean.
public sealed class MeanImputer(string[] columns, double[] values) : ITransformer
{
    public Dataset Transform(Dataset data)
    {
        var rows = new List<Row>(data.Rows.Count);
        foreach (var row in data.Rows)
        {
            var copy = row.Clone();
            for (int c = 0; c < columns.Length; c++)
                if (double.IsNaN(copy.Numbers[columns[c]])) copy.Numbers[columns[c]] = values[c];
            rows.Add(copy);
        }
        return new Dataset(rows);
    }
}

// Outliers are clipped to the fitted 1st–99th percentile range.
public sealed class Clipper(string[] columns, double[] low, double[] high) : ITransformer
{
    public Dataset Transform(Dataset data)
    {
        var rows = new List<Row>(data.Rows.Count);
        foreach (var row in data.Rows)
        {
            var copy = row.Clone();
            for (int c = 0; c < columns.Length; c++)
                copy.Numbers[columns[c]] = Math.Clamp(copy.Numbers[columns[c]], low[c], high[c]);
            rows.Add(copy);
        }
        return new Dataset(rows);
    }
}

// (x - mean) / std, per column.
public sealed class StandardScaler(string[] columns, double[] mean, double[] std) : ITransformer
{
    public Dataset Transform(Dataset data)
    {
        var rows = new List<Row>(data.Rows.Count);
        foreach (var row in data.Rows)
        {
            var copy = row.Clone();
            for (int c = 0; c < columns.Length; c++)
                copy.Numbers[columns[c]] = (copy.Numbers[columns[c]] - mean[c]) / std[c];
            rows.Add(copy);
        }
        return new Dataset(rows);
    }
}

// One 0/1 column per known category ("plan=pro"); unknown categories get all zeros.
public sealed class OneHotEncoder(string[] columns, string[][] categories) : ITransformer
{
    readonly string[][] names = [.. columns.Select((c, i) => categories[i].Select(k => $"{c}={k}").ToArray())];

    public Dataset Transform(Dataset data)
    {
        var rows = new List<Row>(data.Rows.Count);
        foreach (var row in data.Rows)
        {
            var copy = row.Clone();
            for (int c = 0; c < columns.Length; c++)
            {
                string value = copy.Categories[columns[c]];
                for (int k = 0; k < categories[c].Length; k++)
                    copy.Numbers[names[c][k]] = value == categories[c][k] ? 1.0 : 0.0;
                copy.Categories.Remove(columns[c]);
            }
            rows.Add(copy);
        }
        return new Dataset(rows);
    }
}

// The product of two (already scaled) columns, as a new column "left*right".
public sealed class InteractionFeatures((string Left, string Right)[] pairs) : ITransformer
{
    readonly string[] names = [.. pairs.Select(p => $"{p.Left}*{p.Right}")];

    public Dataset Transform(Dataset data)
    {
        var rows = new List<Row>(data.Rows.Count);
        foreach (var row in data.Rows)
        {
            var copy = row.Clone();
            for (int p = 0; p < pairs.Length; p++)
                copy.Numbers[names[p]] = copy.Numbers[pairs[p].Left] * copy.Numbers[pairs[p].Right];
            rows.Add(copy);
        }
        return new Dataset(rows);
    }
}

public sealed class Pipeline(IReadOnlyList<ITransformer> steps)
{
    public Dataset Transform(Dataset data)
    {
        foreach (var step in steps) data = step.Transform(data);
        return data;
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

    public static FeatureMatrix Run(RawTable table, FittedPipeline fitted, string[] modelColumns)
    {
        var pipeline = Build(table, fitted);
        var features = pipeline.Transform(Dataset.FromTable(table));
        return features.ToMatrix(modelColumns);
    }
}
