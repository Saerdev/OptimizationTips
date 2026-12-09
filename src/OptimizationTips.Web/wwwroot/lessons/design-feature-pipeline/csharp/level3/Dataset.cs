// No rows at all: the raw table stays in its columns, and the pipeline is compiled into a
// plan of array indices and constants, resolved once from the fitted statistics and the
// model's column order.

// One numeric input column: where it comes from, where it goes, and its fused
// impute → clip → scale constants.
public readonly record struct NumericStep(
    int Source, int Output, double Impute, double Low, double High, double Mean, double Std);

// One categorical input column: category → output position (unknown categories aren't in it).
public sealed record OneHotStep(int Source, Dictionary<string, int> Outputs);

// Output = output[Left] * output[Right], computed after the numeric steps.
public readonly record struct InteractionStep(int Output, int Left, int Right);

public sealed class FeaturePlan
{
    public required string[] Columns { get; init; }
    public required NumericStep[] Numeric { get; init; }
    public required OneHotStep[] OneHot { get; init; }
    public required InteractionStep[] Interactions { get; init; }

    public static FeaturePlan Compile(RawTable table, FittedPipeline fitted, string[] columns)
    {
        int Position(string column)
        {
            int index = Array.IndexOf(columns, column);
            if (index < 0) throw new ArgumentException($"The model has no column '{column}'.");
            return index;
        }

        var numeric = new NumericStep[table.NumericNames.Length];
        for (int c = 0; c < numeric.Length; c++)
            numeric[c] = new NumericStep(c, Position(table.NumericNames[c]), fitted.ImputeValues[c],
                fitted.ClipLow[c], fitted.ClipHigh[c], fitted.ScaleMean[c], fitted.ScaleStd[c]);

        var oneHot = new OneHotStep[table.CategoricalNames.Length];
        for (int c = 0; c < oneHot.Length; c++)
        {
            var outputs = new Dictionary<string, int>();
            foreach (var category in fitted.Categories[c])
                outputs[category] = Position($"{table.CategoricalNames[c]}={category}");
            oneHot[c] = new OneHotStep(c, outputs);
        }

        var interactions = fitted.Interactions
            .Select(p => new InteractionStep(Position($"{p.Left}*{p.Right}"), Position(p.Left), Position(p.Right)))
            .ToArray();

        return new FeaturePlan { Columns = columns, Numeric = numeric, OneHot = oneHot, Interactions = interactions };
    }
}
