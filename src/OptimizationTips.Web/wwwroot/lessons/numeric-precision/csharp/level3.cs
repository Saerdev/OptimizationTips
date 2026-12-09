public static class Solution
{
    // Level 2's math, rearranged: fold the scaler into the weights, score straight from the
    // float columns, and add up the statistics with four running sums instead of one.
    public static RiskReport ScoreCustomers(FeatureTable table)
    {
        int rows = table.Rows, features = table.Columns.Length;
        float[][] columns = table.Columns;
        int end4 = rows & ~3; // values summed four at a time; the last 0-3 go through a plain loop

        // 1. Column statistics. Four running sums each: an add no longer waits for the one before.
        //    Then fold them into the model:  w * (x - mean) / std  =  (w / std) * x  -  w * mean / std
        var scale = new double[features];
        double intercept = table.Bias;
        for (int j = 0; j < features; j++)
        {
            float[] column = columns[j];
            double s0 = 0, s1 = 0, s2 = 0, s3 = 0;
            for (int i = 0; i < end4; i += 4)
            {
                s0 += column[i];
                s1 += column[i + 1];
                s2 += column[i + 2];
                s3 += column[i + 3];
            }
            for (int i = end4; i < rows; i++) s0 += column[i];
            double mean = (s0 + s1 + s2 + s3) / rows;

            double q0 = 0, q1 = 0, q2 = 0, q3 = 0;
            for (int i = 0; i < end4; i += 4)
            {
                double d0 = column[i] - mean, d1 = column[i + 1] - mean;
                double d2 = column[i + 2] - mean, d3 = column[i + 3] - mean;
                q0 += d0 * d0;
                q1 += d1 * d1;
                q2 += d2 * d2;
                q3 += d3 * d3;
            }
            for (int i = end4; i < rows; i++) q0 += (column[i] - mean) * (column[i] - mean);
            double std = Math.Sqrt((q0 + q1 + q2 + q3) / rows);

            scale[j] = table.Weights[j] / std;
            intercept -= scale[j] * mean;
        }

        // 2. and 3. One pass: each customer's logit, risk and flag, with no temporary columns.
        var flagged = new List<int>();
        double riskSum = 0;
        for (int i = 0; i < rows; i++)
        {
            double logit = intercept;
            for (int j = 0; j < features; j++) logit += scale[j] * columns[j][i];
            double risk = 1 / (1 + Math.Exp(-logit));
            riskSum += risk;
            if (risk >= 0.5) flagged.Add(i);
        }
        return new RiskReport(flagged.ToArray(), riskSum / rows);
    }
}
