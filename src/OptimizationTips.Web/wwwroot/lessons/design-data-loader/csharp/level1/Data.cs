// A PyTorch-style data pipeline: a Dataset that hands out one sample at a time, and a
// DataLoader that shuffles the indices every epoch and collates samples into batches.

// One training example. Features are looked up by name, so the column order of the source
// doesn't matter and a missing column is an obvious KeyNotFoundException.
public sealed class Sample(Dictionary<string, float> features, float label)
{
    public Dictionary<string, float> Features { get; } = features;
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
        {
            var features = new Dictionary<string, float>(FeatureNames.Length);
            for (int f = 0; f < FeatureNames.Length; f++)
                features[FeatureNames[f]] = input.Rows[i][f];
            samples.Add(new Sample(features, input.Labels[i]));
        }
    }

    // Like Dataset.__getitem__: sample i as a feature vector in schema order.
    public (float[] Features, float Label) GetItem(int index)
    {
        var sample = samples[index];
        var x = new float[FeatureNames.Length];
        for (int f = 0; f < x.Length; f++)
            x[f] = sample.Features[FeatureNames[f]];
        return (x, sample.Label);
    }
}

// A mini-batch: one row per sample.
public sealed record Batch(float[,] Features, float[] Labels);

public sealed class DataLoader(TabularDataset dataset, int batchSize, int seed)
{
    readonly Random random = new(seed);

    // One epoch: a fresh random order, then batches of batchSize (the last one may be smaller).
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

    // Like default_collate: stack the samples into one batch matrix.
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

    // Fisher–Yates shuffle of 0..n-1 (what torch.randperm gives the sampler).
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
