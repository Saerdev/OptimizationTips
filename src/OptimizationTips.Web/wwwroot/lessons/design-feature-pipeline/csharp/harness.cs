// The harness builds a raw customer table and the statistics the pipeline was fitted with,
// then transforms the table into model features. It's identical for every level, so the
// timings compare like with like. Setup is not timed; Execute is.

// The raw table, column by column, the way a Parquet or database reader hands it over.
// Missing numbers are NaN; categories the encoder hasn't seen are possible.
public sealed record RawTable(
    int RowCount,
    string[] NumericNames, double[][] Numeric,          // Numeric[c][row]
    string[] CategoricalNames, string[][] Categorical); // Categorical[c][row]

// What fitting the pipeline on last month's data produced (like sklearn's fitted attributes).
public sealed record FittedPipeline(
    double[] ImputeValues,                 // per numeric column: the mean of the non-missing values
    double[] ClipLow, double[] ClipHigh,   // per numeric column: clip outliers to this range
    double[] ScaleMean, double[] ScaleStd, // per numeric column: standardize with these
    string[][] Categories,                 // per categorical column: the known categories, in order
    (string Left, string Right)[] Interactions); // products of two scaled numeric features

// The model's input: Columns in the order the model expects, Values row-major.
public sealed record FeatureMatrix(string[] Columns, double[] Values)
{
    public int RowCount => Values.Length / Columns.Length;
}

public sealed record Input(RawTable Table, FittedPipeline Fitted, string[] ModelColumns);

public static class Harness
{
    static readonly string[] Numeric = ["age", "income", "tenure_months", "purchases_12m", "avg_basket", "days_since_visit"];
    static readonly string[] Categorical = ["plan", "region", "device"];
    static readonly string[][] Known =
    [
        ["free", "basic", "plus", "pro", "enterprise"],
        ["north", "south", "east", "west", "central", "online"],
        ["ios", "android", "web"],
    ];

    // size = number of customers (rows).
    public static Input Setup(int size)
    {
        var random = new Random(42);
        var numeric = new double[Numeric.Length][];
        for (int c = 0; c < Numeric.Length; c++) numeric[c] = new double[size];
        var categorical = new string[Categorical.Length][];
        for (int c = 0; c < Categorical.Length; c++) categorical[c] = new string[size];

        for (int r = 0; r < size; r++)
        {
            double age = 18 + random.Next(60) + random.NextDouble();
            double income = Math.Round(15000 + 90000 * random.NextDouble() * random.NextDouble(), 2);
            if (random.Next(500) == 0) income *= 40;            // a few data-entry outliers
            double tenure = random.Next(120);
            double purchases = random.Next(40);
            double basket = Math.Round(5 + 200 * random.NextDouble(), 2);
            double days = random.Next(365);
            double[] values = [age, income, tenure, purchases, basket, days];
            for (int c = 0; c < values.Length; c++)
                numeric[c][r] = random.Next(20) == 0 ? double.NaN : values[c];   // 5% missing

            for (int c = 0; c < Categorical.Length; c++)
                categorical[c][r] = random.Next(50) == 0 ? "legacy" : Known[c][random.Next(Known[c].Length)];
        }
        var table = new RawTable(size, [.. Numeric], numeric, [.. Categorical], categorical);
        return new Input(table, Fit(table), ModelColumns());
    }

    // The fitted statistics. In production these come from a fit on older data; here we fit on
    // the same table, in Setup, so every level transforms with exactly the same numbers.
    static FittedPipeline Fit(RawTable table)
    {
        int n = Numeric.Length;
        double[] impute = new double[n], low = new double[n], high = new double[n], mean = new double[n], std = new double[n];
        for (int c = 0; c < n; c++)
        {
            var column = table.Numeric[c];
            double sum = 0;
            int count = 0;
            foreach (var v in column) if (!double.IsNaN(v)) { sum += v; count++; }
            impute[c] = sum / count;

            var sorted = column.Select(v => double.IsNaN(v) ? impute[c] : v).Order().ToArray();
            low[c] = sorted[sorted.Length / 100];                 // 1st percentile
            high[c] = sorted[sorted.Length - 1 - sorted.Length / 100]; // 99th percentile

            double s = 0, ss = 0;
            foreach (var v in sorted) { double x = Math.Clamp(v, low[c], high[c]); s += x; ss += x * x; }
            mean[c] = s / sorted.Length;
            std[c] = Math.Sqrt(ss / sorted.Length - mean[c] * mean[c]);
        }
        return new FittedPipeline(impute, low, high, mean, std, Known,
            [("age", "income"), ("tenure_months", "purchases_12m"), ("purchases_12m", "avg_basket")]);
    }

    // Scaled numbers, then one-hot categories ("plan=pro"), then interactions ("age*income").
    static string[] ModelColumns()
    {
        var columns = new List<string>(Numeric);
        for (int c = 0; c < Categorical.Length; c++)
            foreach (var category in Known[c]) columns.Add($"{Categorical[c]}={category}");
        columns.AddRange(["age*income", "tenure_months*purchases_12m", "purchases_12m*avg_basket"]);
        return [.. columns];
    }

    public static FeatureMatrix Execute(Input input) =>
        FeaturePipeline.Run(input.Table, input.Fitted, input.ModelColumns);

    public static string Describe(FeatureMatrix m)
    {
        double sum = 0, checksum = 0;
        for (int i = 0; i < m.Values.Length; i++)
        {
            sum += m.Values[i];
            checksum += m.Values[i] * (i % 7 + 1);
        }
        var firstRow = string.Join(", ", m.Values.Take(m.Columns.Length).Select(v => v.ToString("F6")));
        return $"{m.RowCount} rows × {m.Columns.Length} features, sum {sum:F6}, checksum {checksum:F6}, first row [{firstRow}]";
    }
}
