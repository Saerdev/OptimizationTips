// The harness builds the test data and calls your Solution. It's identical for every level,
// so the timings compare like with like. Setup is not timed; Execute is.

// The nightly churn-risk job. The feature store exports one float32 column per feature (the usual
// format for ML data: Parquet, Arrow and NumPy all store it like this), one value per customer.
// The model is a logistic regression trained on standardized features:
//     z_j    = (x_j - mean_j) / std_j            (mean and std over today's table)
//     logit  = Bias + sum_j Weights[j] * z_j
//     risk   = 1 / (1 + e^-logit)                (a probability between 0 and 1)
// Customers with risk >= 0.5 go to the retention team.
public sealed record FeatureTable(string[] Names, float[][] Columns, double[] Weights, double Bias)
{
    public int Rows => Columns[0].Length;
}

// The rows flagged for the retention team (in row order), and the average risk over everyone.
public sealed record RiskReport(int[] FlaggedRows, double AverageRisk);

public static class Harness
{
    // size = number of customers.
    public static FeatureTable Setup(int size)
    {
        var random = new Random(42);
        string[] names =
        [
            "age", "tenure_months", "monthly_spend", "balance", "products", "support_calls",
            "late_payments", "logins_30d", "discount_share", "days_since_order", "returns_share", "nps",
        ];
        var columns = new float[names.Length][];
        for (int j = 0; j < names.Length; j++) columns[j] = new float[size];

        double Normal() => random.NextDouble() + random.NextDouble() + random.NextDouble() - 1.5;
        for (int i = 0; i < size; i++)
        {
            double engaged = Normal(); // a hidden "how happy is this customer" factor that drives most features
            columns[0][i] = (float)Math.Round(45 + 14 * Normal() + 3 * engaged);
            columns[1][i] = (float)Math.Round(Math.Max(1, 40 + 30 * Normal() + 25 * engaged));
            columns[2][i] = (float)Math.Round(Math.Max(0, 85 + 40 * Normal() + 30 * engaged), 2);
            columns[3][i] = (float)Math.Round(4_000 + 3_000 * Normal() + 2_500 * engaged, 2);
            columns[4][i] = (float)Math.Max(1, Math.Round(2.5 + 1.2 * Normal() + engaged));
            columns[5][i] = (float)Math.Max(0, Math.Round(2 + 2 * Normal() - 2 * engaged));
            columns[6][i] = (float)Math.Max(0, Math.Round(1 + 1.5 * Normal() - 1.5 * engaged));
            columns[7][i] = (float)Math.Max(0, Math.Round(12 + 8 * Normal() + 9 * engaged));
            columns[8][i] = (float)Math.Round(Math.Clamp(0.15 + 0.1 * Normal() - 0.05 * engaged, 0, 1), 4);
            columns[9][i] = (float)Math.Max(0, Math.Round(20 + 15 * Normal() - 15 * engaged));
            columns[10][i] = (float)Math.Round(Math.Clamp(0.08 + 0.06 * Normal() - 0.03 * engaged, 0, 1), 4);
            columns[11][i] = (float)Math.Clamp(Math.Round(7 + 2 * Normal() + 2 * engaged), 0, 10);
        }

        double[] weights = [-0.12, -0.85, -0.40, -0.25, -0.30, 0.55, 0.70, -0.65, 0.20, 0.75, 0.35, -0.50];
        return new FeatureTable(names, columns, weights, Bias: -2.4);
    }

    public static RiskReport Execute(FeatureTable table) => Solution.ScoreCustomers(table);

    public static string Describe(RiskReport report)
    {
        long checksum = 0;
        foreach (int row in report.FlaggedRows) checksum = (checksum * 31 + row + 1) % 1_000_000_007;
        return $"{report.FlaggedRows.Length} customers flagged, first {string.Join(", ", report.FlaggedRows.Take(5))}, " +
               $"checksum {checksum}, average risk {report.AverageRisk.ToString("F4", CultureInfo.InvariantCulture)}";
    }
}
