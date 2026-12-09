public static class Solution
{
    // Level 3, with each loaded value doing more work: one pass per column for both statistics,
    // and four customers scored per step.
    public static RiskReport ScoreCustomers(FeatureTable table)
    {
        int rows = table.Rows, features = table.Columns.Length;
        float[][] columns = table.Columns;
        int end4 = rows & ~3;

        // 1. Mean and variance in one pass. Summing x and x² directly would lose digits when the
        //    variance is computed as E[x²] - E[x]²; summing (x - shift) for a shift close to the
        //    mean (any value from the column will do) keeps both sums small.
        var scale = new double[features];
        double intercept = table.Bias;
        for (int j = 0; j < features; j++)
        {
            float[] column = columns[j];
            double shift = column[0];
            double s0 = 0, s1 = 0, s2 = 0, s3 = 0, q0 = 0, q1 = 0, q2 = 0, q3 = 0;
            for (int i = 0; i < end4; i += 4)
            {
                double d0 = column[i] - shift, d1 = column[i + 1] - shift;
                double d2 = column[i + 2] - shift, d3 = column[i + 3] - shift;
                s0 += d0;
                s1 += d1;
                s2 += d2;
                s3 += d3;
                q0 += d0 * d0;
                q1 += d1 * d1;
                q2 += d2 * d2;
                q3 += d3 * d3;
            }
            for (int i = end4; i < rows; i++)
            {
                double d = column[i] - shift;
                s0 += d;
                q0 += d * d;
            }
            double meanOffset = (s0 + s1 + s2 + s3) / rows;
            double mean = shift + meanOffset;
            double std = Math.Sqrt((q0 + q1 + q2 + q3) / rows - meanOffset * meanOffset);

            scale[j] = table.Weights[j] / std;
            intercept -= scale[j] * mean;
        }

        // 2. and 3. Four customers per step: each column reference and folded weight is loaded
        //    once and used four times, and the four logits are four independent chains.
        var flagged = new List<int>();
        double r0 = 0, r1 = 0, r2 = 0, r3 = 0;
        for (int i = 0; i < end4; i += 4)
        {
            double l0 = intercept, l1 = intercept, l2 = intercept, l3 = intercept;
            for (int j = 0; j < features; j++)
            {
                float[] column = columns[j];
                double a = scale[j];
                l0 += a * column[i];
                l1 += a * column[i + 1];
                l2 += a * column[i + 2];
                l3 += a * column[i + 3];
            }
            double k0 = 1 / (1 + Math.Exp(-l0)), k1 = 1 / (1 + Math.Exp(-l1));
            double k2 = 1 / (1 + Math.Exp(-l2)), k3 = 1 / (1 + Math.Exp(-l3));
            r0 += k0;
            r1 += k1;
            r2 += k2;
            r3 += k3;
            if (k0 >= 0.5) flagged.Add(i);
            if (k1 >= 0.5) flagged.Add(i + 1);
            if (k2 >= 0.5) flagged.Add(i + 2);
            if (k3 >= 0.5) flagged.Add(i + 3);
        }
        for (int i = end4; i < rows; i++)
        {
            double logit = intercept;
            for (int j = 0; j < features; j++) logit += scale[j] * columns[j][i];
            double risk = 1 / (1 + Math.Exp(-logit));
            r0 += risk;
            if (risk >= 0.5) flagged.Add(i);
        }
        return new RiskReport(flagged.ToArray(), (r0 + r1 + r2 + r3) / rows);
    }
}
