// The compiled pipeline: one loop over the rows that does every step for each value as it
// passes, reading the raw columns and writing the output matrix directly.
public static class FeaturePipeline
{
    public static FeatureMatrix Run(RawTable table, FittedPipeline fitted, string[] modelColumns)
    {
        var plan = FeaturePlan.Compile(table, fitted, modelColumns);
        return Execute(plan, table);
    }

    public static FeatureMatrix Execute(FeaturePlan plan, RawTable table)
    {
        int width = plan.Columns.Length;
        var output = new double[table.RowCount * width];   // one-hot zeros come for free
        var numeric = plan.Numeric;
        var oneHot = plan.OneHot;
        var interactions = plan.Interactions;

        for (int r = 0; r < table.RowCount; r++)
        {
            var row = output.AsSpan(r * width, width);

            // Impute, clip and scale, fused: each value is read once and written once.
            foreach (var step in numeric)
            {
                double v = table.Numeric[step.Source][r];
                if (double.IsNaN(v)) v = step.Impute;
                v = Math.Clamp(v, step.Low, step.High);
                row[step.Output] = (v - step.Mean) / step.Std;
            }

            // One-hot: a single 1.0 in the category's column; unknown categories stay all zero.
            foreach (var step in oneHot)
                if (step.Outputs.TryGetValue(table.Categorical[step.Source][r], out int at))
                    row[at] = 1.0;

            foreach (var step in interactions)
                row[step.Output] = row[step.Left] * row[step.Right];
        }
        return new FeatureMatrix(plan.Columns, output);
    }
}
