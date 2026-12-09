public static class Solution
{
    public static Neighbor[][] Search(SearchBatch batch)
    {
        var results = new Neighbor[batch.Queries.Length][];
        for (int q = 0; q < batch.Queries.Length; q++)
        {
            float[] query = batch.Queries[q];

            // Measure the distance to every product, sort, keep the K closest.
            results[q] = batch.Catalog
                .Select(product => new Neighbor(product.Id, SquaredDistance(query, product.Embedding)))
                .OrderBy(n => n.Distance)
                .ThenBy(n => n.Id)
                .Take(batch.K)
                .ToArray();
        }
        return results;
    }

    static float SquaredDistance(float[] a, float[] b)
    {
        float sum = 0;
        for (int i = 0; i < a.Length; i++)
        {
            float d = a[i] - b[i];
            sum += d * d;
        }
        return sum;
    }
}
