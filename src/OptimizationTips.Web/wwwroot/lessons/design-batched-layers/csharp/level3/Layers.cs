// A batch still has one row per sample, and it also lists each row's nonzero values. Most
// pixels are blank and about half of every ReLU's outputs are 0, and a 0 adds nothing to a
// dot product, so the layers only visit the values in the list.
public sealed class Batch(int capacityRows, int cols)
{
    public readonly float[] Data = new float[capacityRows * cols];    // row-major
    public readonly int[] Index = new int[capacityRows * cols];       // per row: columns that aren't 0,
    public readonly float[] Value = new float[capacityRows * cols];   // and their values, in order
    public readonly int[] Count = new int[capacityRows];              // per row: how many
    public readonly int Cols = cols;
    public int Rows;

    // Rebuilds row s's list of nonzero values, without a branch per value.
    public unsafe void ListNonzeros(int s)
    {
        fixed (float* data = Data, values = Value)
        fixed (int* indices = Index)
        {
            float* row = data + s * Cols;
            int* index = indices + s * Cols;
            float* value = values + s * Cols;
            int n = 0;
            for (int c = 0; c < Cols; c++)
            {
                float v = row[c];
                index[n] = c;          // always written, only kept if v isn't 0
                value[n] = v;
                n += v != 0 ? 1 : 0;
            }
            Count[s] = n;
        }
    }
}

public interface ILayer
{
    // The returned batch belongs to the layer and is overwritten by its next call.
    Batch Forward(Batch input);
}

// A dense layer with an optional ReLU, like Keras's Dense(128, activation="relu").
public sealed class Dense : ILayer
{
    const int Tile = 16;   // outputs computed together, one running sum each
    readonly int inputs, tiles;
    readonly float[] packed;   // packed[(t * In + i) * Tile + j]: weight from input i to output t * Tile + j
    readonly float[] bias;
    readonly bool relu;
    readonly Batch output;

    public Dense(DenseWeights weights, bool relu, int maxBatch)
    {
        inputs = weights.In;
        tiles = (weights.Out + Tile - 1) / Tile;
        this.relu = relu;

        // Reorder the weights once, input-major in tiles of 16 outputs: the 16 weights that
        // input i contributes to a tile are neighbours. A layer whose width isn't a multiple
        // of 16 is padded with outputs of weight 0 and bias 0, which nobody reads.
        packed = new float[tiles * inputs * Tile];
        for (int o = 0; o < weights.Out; o++)
            for (int i = 0; i < inputs; i++)
                packed[((o / Tile) * inputs + i) * Tile + o % Tile] = weights.Weights[o * inputs + i];
        bias = new float[tiles * Tile];
        weights.Bias.CopyTo(bias, 0);
        output = new Batch(maxBatch, tiles * Tile);
    }

    public unsafe Batch Forward(Batch input)
    {
        if (input.Cols != inputs)
            throw new ArgumentException($"Dense layer expects {inputs} inputs, got {input.Cols}.");

        int rows = input.Rows, cols = output.Cols;
        output.Rows = rows;

        // Pointers, pinned once per call: the hot loop has no bounds checks, no calls and no
        // allocations, only loads and multiply-adds.
        fixed (float* weights = packed, biases = bias, y = output.Data, values = input.Value)
        fixed (int* indices = input.Index, counts = input.Count)
        {
            for (int t = 0; t < tiles; t++)
            {
                // This tile's weights are used for the whole batch before moving to the next tile.
                float* tile = weights + t * inputs * Tile;
                float* b = biases + t * Tile;
                for (int s = 0; s < rows; s++)
                {
                    int* index = indices + s * inputs;
                    float* value = values + s * inputs;
                    int n = counts[s];
                    float a0 = 0, a1 = 0, a2 = 0, a3 = 0, a4 = 0, a5 = 0, a6 = 0, a7 = 0;
                    float a8 = 0, a9 = 0, a10 = 0, a11 = 0, a12 = 0, a13 = 0, a14 = 0, a15 = 0;
                    for (int k = 0; k < n; k++)
                    {
                        // One nonzero input, sixteen outputs: sixteen independent sums, and the
                        // input value is loaded once for all of them. Zero inputs never get here.
                        float v = value[k];
                        float* w = tile + index[k] * Tile;
                        a0 = MathF.FusedMultiplyAdd(w[0], v, a0);
                        a1 = MathF.FusedMultiplyAdd(w[1], v, a1);
                        a2 = MathF.FusedMultiplyAdd(w[2], v, a2);
                        a3 = MathF.FusedMultiplyAdd(w[3], v, a3);
                        a4 = MathF.FusedMultiplyAdd(w[4], v, a4);
                        a5 = MathF.FusedMultiplyAdd(w[5], v, a5);
                        a6 = MathF.FusedMultiplyAdd(w[6], v, a6);
                        a7 = MathF.FusedMultiplyAdd(w[7], v, a7);
                        a8 = MathF.FusedMultiplyAdd(w[8], v, a8);
                        a9 = MathF.FusedMultiplyAdd(w[9], v, a9);
                        a10 = MathF.FusedMultiplyAdd(w[10], v, a10);
                        a11 = MathF.FusedMultiplyAdd(w[11], v, a11);
                        a12 = MathF.FusedMultiplyAdd(w[12], v, a12);
                        a13 = MathF.FusedMultiplyAdd(w[13], v, a13);
                        a14 = MathF.FusedMultiplyAdd(w[14], v, a14);
                        a15 = MathF.FusedMultiplyAdd(w[15], v, a15);
                    }
                    float* r = y + s * cols + t * Tile;
                    r[0] = a0 + b[0]; r[1] = a1 + b[1]; r[2] = a2 + b[2]; r[3] = a3 + b[3];
                    r[4] = a4 + b[4]; r[5] = a5 + b[5]; r[6] = a6 + b[6]; r[7] = a7 + b[7];
                    r[8] = a8 + b[8]; r[9] = a9 + b[9]; r[10] = a10 + b[10]; r[11] = a11 + b[11];
                    r[12] = a12 + b[12]; r[13] = a13 + b[13]; r[14] = a14 + b[14]; r[15] = a15 + b[15];
                }
            }

            if (relu)
            {
                // The ReLU runs on the output while it's still in cache, then each row's nonzero
                // list is built for the next layer.
                for (int s = 0; s < rows; s++)
                {
                    float* r = y + s * cols;
                    for (int c = 0; c < cols; c++)
                        r[c] = r[c] > 0 ? r[c] : 0;
                    output.ListNonzeros(s);
                }
            }
        }
        return output;
    }
}
