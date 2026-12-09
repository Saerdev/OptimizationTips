// The same flat dataset and index-shuffling loader as level 3. The one addition: the batch
// also exposes its raw parts (the dataset's buffers and its window of the permutation), so a
// training kernel can walk them directly instead of calling Row(k) per sample.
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

    public ReadOnlySpan<float> Features => features;   // the whole buffer, row-major
    public ReadOnlySpan<float> Labels => labels;
    public ReadOnlySpan<float> Row(int index) => features.AsSpan(index * FeatureCount, FeatureCount);
    public float Label(int index) => labels[index];
}

// Samples order[start] .. order[start + Count - 1] of the dataset. The loader reuses one Batch
// and moves its window, so a Batch is only valid until the loader moves on.
public sealed class Batch(TabularDataset dataset, int[] order)
{
    int start;
    public int Count { get; private set; }
    public TabularDataset Dataset => dataset;

    internal void MoveTo(int first, int count)
    {
        start = first;
        Count = count;
    }

    // The dataset indices of this batch's samples, in batch order.
    public ReadOnlySpan<int> Indices => order.AsSpan(start, Count);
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
