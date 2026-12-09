// The harness builds the test data and calls your Solution. It's identical for every level,
// so the timings compare like with like. Setup is not timed; Execute is.

// A product in the catalog: its category in the shop (running shoes, phone cases, ...) and its
// embedding, 32 numbers from the recommendation model.
// Products that are alike have embeddings that are close together, and most products lie
// close to the other products of their category.
public sealed record Product(int Id, int Category, float[] Embedding);

// "Customers who viewed this also liked": for each query embedding, the K catalog products
// with the smallest squared Euclidean distance, closest first (ties: lower Id first).
public sealed record SearchBatch(Product[] Catalog, float[][] Queries, int K);

public readonly record struct Neighbor(int Id, float Distance); // Distance is the squared distance

public static class Harness
{
    public const int Dimensions = 32;
    public const int CatalogSize = 25_000;
    public const int Categories = 125;
    public const int K = 10;

    // Every level measures distances with exactly this arithmetic: add the squared differences
    // in a float, dimension 0 first. So every level gets bit-identical distances.
    //     float sum = 0;
    //     for (int i = 0; i < Dimensions; i++) { float d = a[i] - b[i]; sum += d * d; }

    // size = number of queries.
    public static SearchBatch Setup(int size)
    {
        var random = new Random(42);
        float Noise(double scale) => (float)((random.NextDouble() + random.NextDouble() + random.NextDouble() - 1.5) * scale);

        // Products of the same category have embeddings around a common center.
        var centers = new float[Categories][];
        for (int c = 0; c < Categories; c++)
        {
            centers[c] = new float[Dimensions];
            for (int i = 0; i < Dimensions; i++) centers[c][i] = Noise(1.0);
        }

        var catalog = new Product[CatalogSize];
        for (int p = 0; p < CatalogSize; p++)
        {
            int category = random.Next(Categories);
            var center = centers[category];
            var embedding = new float[Dimensions];
            for (int i = 0; i < Dimensions; i++) embedding[i] = center[i] + Noise(0.4);
            if (random.Next(100) == 0) category = random.Next(Categories); // about 1% are in the wrong category
            catalog[p] = new Product(p + 1, category, embedding);
        }

        // The queries are the embeddings of products being viewed right now.
        var queries = new float[size][];
        for (int q = 0; q < size; q++)
        {
            var center = centers[random.Next(Categories)];
            queries[q] = new float[Dimensions];
            for (int i = 0; i < Dimensions; i++) queries[q][i] = center[i] + Noise(0.4);
        }
        return new SearchBatch(catalog, queries, K);
    }

    public static Neighbor[][] Execute(SearchBatch batch) => Solution.Search(batch);

    public static string Describe(Neighbor[][] results)
    {
        long checksum = 0;
        double kthDistances = 0;
        foreach (var neighbors in results)
        {
            for (int r = 0; r < neighbors.Length; r++)
                checksum = (checksum * 31 + (long)neighbors[r].Id * (r + 1)) % 1_000_000_007;
            kthDistances += neighbors[^1].Distance;
        }
        return $"{results.Length} queries, first: [{string.Join(", ", results[0].Select(n => n.Id))}], " +
               $"average {results[0].Length}th distance {(kthDistances / results.Length).ToString("F4", CultureInfo.InvariantCulture)}, " +
               $"checksum {checksum}";
    }
}
