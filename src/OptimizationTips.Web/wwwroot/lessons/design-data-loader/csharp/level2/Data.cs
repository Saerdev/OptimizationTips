// The same Dataset and DataLoader, but a sample's features are a float[] in schema order:
// the names are resolved once, when the dataset is built, instead of on every access.
public sealed class Sample(float[] features, float label)
{
    public float[] Features { get; } = features;   // indexed by position in FeatureNames
    public float Label { get; } = label;
}

public sealed class TabularDataset
{
    readonly List<Sample> samples = [];
    public string[] FeatureNames { get; }
    public int Count => samples.Count;

    public TabularDataset(Input input)
    {
        FeatureNames = input.FeatureNames;
        for (int i = 0; i < input.Rows.Length; i++)
            samples.Add(new Sample((float[])input.Rows[i].Clone(), input.Labels[i]));
    }

    // Sample i's own feature array; callers must not modify it.
    public (float[] Features, float Label) GetItem(int index)
    {
        var sample = samples[index];
        return (sample.Features, sample.Label);
    }
}

// A mini-batch: one row per sample.
public sealed record Batch(float[,] Features, float[] Labels);

public sealed class DataLoader(TabularDataset dataset, int batchSize, int seed)
{
    readonly Random random = new(seed);

    public IEnumerable<Batch> Epoch()
    {
        var order = Shuffled(dataset.Count);
        for (int start = 0; start < order.Length; start += batchSize)
        {
            var items = new List<(float[] Features, float Label)>();
            for (int i = start; i < Math.Min(start + batchSize, order.Length); i++)
                items.Add(dataset.GetItem(order[i]));
            yield return Collate(items);
        }
    }

    static Batch Collate(List<(float[] Features, float Label)> items)
    {
        int features = items[0].Features.Length;
        var x = new float[items.Count, features];
        var y = new float[items.Count];
        for (int s = 0; s < items.Count; s++)
        {
            for (int f = 0; f < features; f++) x[s, f] = items[s].Features[f];
            y[s] = items[s].Label;
        }
        return new Batch(x, y);
    }

    int[] Shuffled(int n)
    {
        var order = new int[n];
        for (int i = 0; i < n; i++) order[i] = i;
        for (int i = n - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            (order[i], order[j]) = (order[j], order[i]);
        }
        return order;
    }
}
