// The harness builds the test data and calls your Solution. It's identical for every level,
// so the timings compare like with like. Setup is not timed; Execute is.

// One batch through the first layer of a transformer's feed-forward block: Embeddings is n × 1024
// (one row per token), Weights is 1024 × 4096 (one row per input dimension). The result is n × 4096.
public sealed record Batch(double[,] Embeddings, double[,] Weights);

public static class Harness
{
    public const int InputDims = 1024;
    public const int OutputDims = 4096;

    // size = number of token embeddings in the batch.
    //
    // The values are small whole numbers (-8 to 8), the way a quantized model stores them. That keeps
    // every product and every sum exact in a double, so all levels give *exactly* the same matrix even
    // though they add the products up in different orders. With arbitrary doubles, a different loop
    // order changes the last few bits of each result: that's normal, and NumPy gives slightly different
    // answers on different machines for the same reason.
    public static Batch Setup(int size)
    {
        var random = new Random(42);
        var embeddings = new double[size, InputDims];
        for (int i = 0; i < size; i++)
            for (int k = 0; k < InputDims; k++) embeddings[i, k] = random.Next(-8, 9);
        var weights = new double[InputDims, OutputDims];
        for (int k = 0; k < InputDims; k++)
            for (int j = 0; j < OutputDims; j++) weights[k, j] = random.Next(-8, 9);
        return new Batch(embeddings, weights);
    }

    public static double[,] Execute(Batch batch) =>
        Solution.Multiply(batch.Embeddings, batch.Weights);

    public static string Describe(double[,] result)
    {
        int rows = result.GetLength(0), cols = result.GetLength(1);
        long sum = 0, checksum = 0;
        for (int i = 0; i < rows; i++)
        {
            for (int j = 0; j < cols; j++)
            {
                long value = (long)result[i, j];
                sum += value;
                checksum += value * ((i * 31 + j) % 7 + 1);
            }
        }
        return $"{rows} x {cols} outputs, sum {sum}, " +
               $"[0,0] = {result[0, 0]}, [{rows - 1},{cols - 1}] = {result[rows - 1, cols - 1]}, checksum {checksum}";
    }
}
