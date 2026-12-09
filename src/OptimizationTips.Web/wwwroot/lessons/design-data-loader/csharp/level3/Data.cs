// The whole dataset is one contiguous row-major buffer, like a NumPy array or a memory-mapped
// file. A batch is a view: the dataset, the epoch's permutation and a window into it.
// Nothing is copied per sample or per batch.
public sealed class TabularDataset
{
    public string[] FeatureNames { get; }
    public int Count { get; }
    public int FeatureCount { get; }
    readonly float[] features;   // features[i * FeatureCount + f]
    readonly float[] labels;

    public TabularDataset(Input input)
    {
        FeatureNames = input.FeatureNames;
        Count = input.Rows.Length;
        FeatureCount = FeatureNames.Length;
        features = new float[Count * FeatureCount];
        labels = (float[])input.Labels.Clone();
        for (int i = 0; i < Count; i++)
            input.Rows[i].AsSpan(0, FeatureCount).CopyTo(features.AsSpan(i * FeatureCount));
    }

    public ReadOnlySpan<float> Row(int index) => features.AsSpan(index * FeatureCount, FeatureCount);
    public float Label(int index) => labels[index];
}

// Samples order[start] .. order[start + Count - 1] of the dataset. The loader reuses one Batch
// and moves its window, so a Batch is only valid until the loader moves on.
public sealed class Batch(TabularDataset dataset, int[] order)
{
    int start;
    public int Count { get; private set; }

    internal void MoveTo(int first, int count)
    {
        start = first;
        Count = count;
    }

    public ReadOnlySpan<float> Row(int k) => dataset.Row(order[start + k]);
    public float Label(int k) => dataset.Label(order[start + k]);
}

public sealed class DataLoader(TabularDataset dataset, int batchSize, int seed)
{
    readonly Random random = new(seed);
    readonly int[] order = new int[dataset.Count];

    public IEnumerable<Batch> Epoch()
    {
        Shuffle();
        var batch = new Batch(dataset, order);
        for (int start = 0; start < order.Length; start += batchSize)
        {
            batch.MoveTo(start, Math.Min(batchSize, order.Length - start));
            yield return batch;
        }
    }

    // Fisher–Yates shuffle of 0..n-1, into the same array every epoch.
    void Shuffle()
    {
        int n = order.Length;
        for (int i = 0; i < n; i++) order[i] = i;
        for (int i = n - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            (order[i], order[j]) = (order[j], order[i]);
        }
    }
}
