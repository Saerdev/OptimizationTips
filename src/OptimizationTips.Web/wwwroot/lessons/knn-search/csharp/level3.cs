public static class Solution
{
    // Rounding in the float distances is around 1e-5 here. Only skip something when its bound
    // beats the K-th best distance by a clear 0.001, so skipping never changes an answer.
    const double Margin = 1e-3;

    sealed class WorstFirst : IComparer<(float Distance, int Id)>
    {
        public int Compare((float Distance, int Id) a, (float Distance, int Id) b)
        {
            int byDistance = b.Distance.CompareTo(a.Distance);
            return byDistance != 0 ? byDistance : b.Id.CompareTo(a.Id);
        }
    }

    public static Neighbor[][] Search(SearchBatch batch)
    {
        Product[] catalog = batch.Catalog;
        int n = catalog.Length, dims = catalog[0].Embedding.Length, k = batch.K;

        // ---- Build the index: once per batch, shared by every query. ----

        // 1. Use the shop's categories as clusters: products in a category are mostly alike.
        //    Count the products per category, and give every category a centroid (its mean embedding).
        int clusters = 0;
        foreach (var p in catalog) clusters = Math.Max(clusters, p.Category + 1);
        var start = new int[clusters + 1];
        var sums = new double[clusters * dims];
        foreach (var p in catalog)
        {
            start[p.Category + 1]++;
            float[] e = p.Embedding;
            int at = p.Category * dims;
            for (int i = 0; i < e.Length; i++) sums[at + i] += e[i];
        }
        var centroids = new float[clusters * dims];
        for (int c = 0; c < clusters; c++)
            for (int i = 0; i < dims; i++)
                centroids[c * dims + i] = start[c + 1] == 0 ? 0 : (float)(sums[c * dims + i] / start[c + 1]);

        // 2. List the products cluster by cluster (cluster c is members[start[c] .. start[c + 1]]),
        //    each with its distance to the centroid, sorted by that distance within the cluster.
        for (int c = 0; c < clusters; c++) start[c + 1] += start[c];
        var next = start[..^1];
        var members = new int[n]; // index into the catalog
        var toCentroid = new double[n];
        for (int p = 0; p < n; p++)
        {
            int slot = next[catalog[p].Category]++;
            members[slot] = p;
            toCentroid[slot] = Math.Sqrt(PartialDistance(catalog[p].Embedding, centroids, catalog[p].Category * dims, float.PositiveInfinity));
        }
        for (int c = 0; c < clusters; c++) Array.Sort(toCentroid, members, start[c], start[c + 1] - start[c]);

        // ---- Answer the queries. ----
        var heap = new PriorityQueue<int, (float Distance, int Id)>(k + 1, new WorstFirst());
        var centroidDistance = new double[clusters];
        var visitOrder = new int[clusters];
        var results = new Neighbor[batch.Queries.Length][];
        for (int q = 0; q < batch.Queries.Length; q++)
        {
            float[] query = batch.Queries[q];
            for (int c = 0; c < clusters; c++)
            {
                centroidDistance[c] = Math.Sqrt(PartialDistance(query, centroids, c * dims, float.PositiveInfinity));
                visitOrder[c] = c;
            }
            // Visit the closest cluster first: it fills the list with good candidates, so the bound
            // below is tight from the start. The order of the others matters much less.
            int closest = 0;
            for (int c = 1; c < clusters; c++) if (centroidDistance[c] < centroidDistance[closest]) closest = c;
            (visitOrder[0], visitOrder[closest]) = (visitOrder[closest], visitOrder[0]);

            heap.Clear();
            float worst = float.PositiveInfinity;   // K-th best squared distance so far
            double limit = double.PositiveInfinity; // K-th best distance, plus the margin

            foreach (int c in visitOrder)
            {
                // Triangle inequality: for every member x, |q - x| >= | |q - c| - |x - c| |.
                // So only members with |x - c| between |q - c| - limit and |q - c| + limit can make
                // the list. Members are sorted by |x - c|: find where that range starts, stop at its end.
                double dq = centroidDistance[c];
                int first = FirstAtLeast(toCentroid, start[c], start[c + 1], dq - limit);
                for (int slot = first; slot < start[c + 1]; slot++)
                {
                    if (toCentroid[slot] > dq + limit) break;

                    float sum = PartialDistance(query, catalog[members[slot]].Embedding, 0, worst);
                    if (sum > worst) continue;

                    int id = catalog[members[slot]].Id;
                    if (heap.Count < k)
                    {
                        heap.Enqueue(id, (sum, id));
                    }
                    else
                    {
                        heap.TryPeek(out _, out var top);
                        if (sum > top.Distance || (sum == top.Distance && id > top.Id)) continue;
                        heap.EnqueueDequeue(id, (sum, id));
                    }
                    if (heap.Count == k)
                    {
                        heap.TryPeek(out _, out var kth);
                        worst = kth.Distance;
                        limit = Math.Sqrt(worst) + Margin;
                    }
                }
            }

            var neighbors = new Neighbor[heap.Count];
            for (int r = neighbors.Length - 1; r >= 0; r--)
            {
                heap.TryDequeue(out int id, out var key);
                neighbors[r] = new Neighbor(id, key.Distance);
            }
            results[q] = neighbors;
        }
        return results;
    }

    // The squared distance from a to the vector at b[offset..], added up exactly as in level 1.
    // Gives up early (returning a value > stopAbove) once the sum passes stopAbove.
    static float PartialDistance(float[] a, float[] b, int offset, float stopAbove)
    {
        float sum = 0;
        for (int i = 0; i < a.Length; i++)
        {
            float d = a[i] - b[offset + i];
            sum += d * d;
            if ((i & 7) == 7 && sum > stopAbove) return sum;
        }
        return sum;
    }

    // Binary search in sorted[from..to): the first position whose value is >= target.
    static int FirstAtLeast(double[] sorted, int from, int to, double target)
    {
        while (from < to)
        {
            int mid = (from + to) >>> 1;
            if (sorted[mid] < target) from = mid + 1;
            else to = mid;
        }
        return from;
    }
}
