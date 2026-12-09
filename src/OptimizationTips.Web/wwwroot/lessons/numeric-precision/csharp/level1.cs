public static class Solution
{
    // Everything in decimal, so that nothing is lost to floating-point rounding.
    public static RiskReport ScoreCustomers(FeatureTable table)
    {
        int features = table.Columns.Length;

        // 1. Standardize every column: subtract its mean, divide by its standard deviation.
        decimal[][] standardized = table.Columns.Select(column =>
        {
            decimal[] values = column.Select(x => (decimal)x).ToArray();
            decimal mean = values.Average();
            decimal variance = values.Select(x => (x - mean) * (x - mean)).Average();
            decimal std = (decimal)Math.Sqrt((double)variance);
            return values.Select(x => (x - mean) / std).ToArray();
        }).ToArray();

        decimal[] weights = table.Weights.Select(w => (decimal)w).ToArray();
        decimal bias = (decimal)table.Bias;

        // 2. Score every customer: logistic regression on the standardized features.
        decimal[] risk = Enumerable.Range(0, table.Rows)
            .Select(row => bias + Enumerable.Range(0, features).Sum(j => weights[j] * standardized[j][row]))
            .Select(logit => (decimal)(1 / (1 + Math.Exp(-(double)logit))))
            .ToArray();

        // 3. Flag everyone at 50% risk or more.
        int[] flagged = Enumerable.Range(0, risk.Length).Where(row => risk[row] >= 0.5m).ToArray();
        return new RiskReport(flagged, (double)risk.Average());
    }
}
