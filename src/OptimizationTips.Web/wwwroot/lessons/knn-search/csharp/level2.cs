public static class Solution
{
    // Orders the heap so that the *worst* of the current K best is on top: farthest first,
    // and on equal distance the higher Id (which loses the tie) first.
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
        int k = batch.K;
        var heap = new PriorityQueue<int, (float Distance, int Id)>(k + 1, new WorstFirst());
        var results = new Neighbor[batch.Queries.Length][];

        for (int q = 0; q < batch.Queries.Length; q++)
        {
            float[] query = batch.Queries[q];
            heap.Clear();
            float worst = float.PositiveInfinity; // the K-th best distance so far

            foreach (var product in batch.Catalog)
            {
                float[] e = product.Embedding;
                float sum = 0;
                bool tooFar = false;
                for (int i = 0; i < e.Length; i++)
                {
                    float d = query[i] - e[i];
                    sum += d * d;
                    // Squares are never negative, so the sum only grows. Once it's past the K-th best,
                    // this product can't make the list: stop measuring (checked every 8 dimensions).
                    if ((i & 7) == 7 && sum > worst) { tooFar = true; break; }
                }
                if (tooFar) continue;

                if (heap.Count < k)
                {
                    heap.Enqueue(product.Id, (sum, product.Id));
                }
                else
                {
                    heap.TryPeek(out _, out var top);
                    if (sum > top.Distance || (sum == top.Distance && product.Id > top.Id)) continue;
                    heap.EnqueueDequeue(product.Id, (sum, product.Id));
                }
                if (heap.Count == k) { heap.TryPeek(out _, out var kth); worst = kth.Distance; }
            }

            // Empty the heap: it hands out the worst first, so fill the result from the back.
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
}
