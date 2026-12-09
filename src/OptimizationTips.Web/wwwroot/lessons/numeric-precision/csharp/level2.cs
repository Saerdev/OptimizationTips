public static class Solution
{
    // The same three steps in double, with plain loops instead of LINQ.
    public static RiskReport ScoreCustomers(FeatureTable table)
    {
        int rows = table.Rows, features = table.Columns.Length;

        // 1. Standardize every column.
        var standardized = new double[features][];
        for (int j = 0; j < features; j++)
        {
            float[] column = table.Columns[j];
            double sum = 0;
            for (int i = 0; i < rows; i++) sum += column[i];
            double mean = sum / rows;

            double squares = 0;
            for (int i = 0; i < rows; i++)
            {
                double d = column[i] - mean;
                squares += d * d;
            }
            double std = Math.Sqrt(squares / rows);

            var z = new double[rows];
            double invStd = 1 / std; // multiplying is several times cheaper than dividing
            for (int i = 0; i < rows; i++) z[i] = (column[i] - mean) * invStd;
            standardized[j] = z;
        }

        // 2. and 3. Score every customer and flag the risky ones.
        var flagged = new List<int>();
        double riskSum = 0;
        for (int i = 0; i < rows; i++)
        {
            double logit = table.Bias;
            for (int j = 0; j < features; j++) logit += table.Weights[j] * standardized[j][i];
            double risk = 1 / (1 + Math.Exp(-logit));
            riskSum += risk;
            if (risk >= 0.5) flagged.Add(i);
        }
        return new RiskReport(flagged.ToArray(), riskSum / rows);
    }
}
