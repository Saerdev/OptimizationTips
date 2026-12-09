// The harness builds a tabular training set, as it comes out of the feature store, and trains
// a linear model on it for a few epochs. It's identical for every level, so the timings compare
// like with like. Setup is not timed; Execute is.

// FeatureNames: the columns, in schema order. Rows[i][f] is feature f of sample i.
public sealed record Input(string[] FeatureNames, float[][] Rows, float[] Labels);

// The training loss of every epoch, and the trained weights (one per feature, then the bias).
public sealed record Report(double[] EpochLosses, float[] Weights);

public static class Harness
{
    public const int Epochs = 4;
    public const int BatchSize = 64;
    public const float LearningRate = 0.02f;
    public const int ShuffleSeed = 7;

    public static readonly string[] FeatureNames =
    [
        "age", "tenure_months", "monthly_spend", "orders_90d", "returns_90d", "avg_basket",
        "days_since_order", "sessions_30d", "pages_per_session", "support_tickets", "discount_rate",
        "app_user", "newsletter", "household_size", "income_band", "distance_to_store",
        "category_grocery", "category_fashion", "category_electronics", "category_home",
        "category_beauty", "category_sports", "payment_card", "payment_wallet", "night_owl",
        "weekend_share", "coupon_uses", "referrals", "reviews_written", "wishlist_size",
        "cart_abandons", "loyalty_points",
    ];

    // size = number of samples in the training set.
    public static Input Setup(int size)
    {
        var random = new Random(42);
        int features = FeatureNames.Length;
        var trueWeights = new float[features];
        for (int f = 0; f < features; f++) trueWeights[f] = (float)(random.NextDouble() * 2 - 1);

        var rows = new float[size][];
        var labels = new float[size];
        for (int i = 0; i < size; i++)
        {
            var row = new float[features];
            double label = 0.5;
            for (int f = 0; f < features; f++)
            {
                row[f] = (float)(random.NextDouble() * 2 - 1);   // already standardized
                label += trueWeights[f] * row[f];
            }
            rows[i] = row;
            labels[i] = (float)(label + (random.NextDouble() - 0.5) * 0.2);
        }
        return new Input([.. FeatureNames], rows, labels);
    }

    public static Report Execute(Input input) => Trainer.Run(input);

    public static string Describe(Report report)
    {
        double checksum = 0;
        for (int i = 0; i < report.Weights.Length; i++) checksum += report.Weights[i] * (i % 7 + 1);
        var losses = string.Join(", ", report.EpochLosses.Select(l => l.ToString("F6")));
        return $"{report.EpochLosses.Length} epochs, mean squared error per epoch [{losses}], " +
               $"bias {report.Weights[^1]:F6}, weights checksum {checksum:F6}";
    }
}
