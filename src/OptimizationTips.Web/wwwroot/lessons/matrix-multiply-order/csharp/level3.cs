public static unsafe class Solution
{
    // The kernel computes a 4 × 4 block of C in 16 local variables, which the JIT keeps in
    // registers. Each step loads 4 numbers of A and 4 of B and does 16 multiply-adds with them.
    const int Block = 4;

    public static double[,] Multiply(double[,] a, double[,] b)
    {
        int n = a.GetLength(0), inner = b.GetLength(0), m = b.GetLength(1);
        var c = new double[n, m];
        int fullRows = n / Block * Block, fullCols = m / Block * Block;

        var packedA = new double[fullRows * inner];
        var strip = new double[inner * Block];   // one strip of B: 4 columns, all rows (32 KB)

        // A [,] array is one block of memory, row after row: row r starts at r × (row length).
        fixed (double* pa = a, pb = b, pc = c, packA = packedA, packB = strip)
        {
            // Pack A once: within each block of 4 rows, the 4 values for the same k sit side by side.
            for (int i0 = 0; i0 < fullRows; i0 += Block)
                for (int r = 0; r < Block; r++)
                {
                    double* rowA = pa + (i0 + r) * inner;
                    double* to = packA + i0 * inner + r;
                    for (int k = 0; k < inner; k++)
                        to[k * Block] = rowA[k];
                }

            for (int j0 = 0; j0 < fullCols; j0 += Block)
            {
                double* w = packB;
                for (int k = 0; k < inner; k++, w += Block)
                {
                    double* rowB = pb + k * m + j0;
                    w[0] = rowB[0]; w[1] = rowB[1]; w[2] = rowB[2]; w[3] = rowB[3];
                }

                // Every block of 4 rows of A reuses the strip while it is in the L1 cache.
                for (int i0 = 0; i0 < fullRows; i0 += Block)
                    Kernel(packA + i0 * inner, packB, inner, pc + i0 * m + j0, m);
            }

            // Leftovers with level 2's loop: the last rows when n isn't a multiple of 4,
            // and the last columns when m isn't.
            for (int i = 0; i < n; i++)
            {
                int jStart = i < fullRows ? fullCols : 0;
                double* rowA = pa + i * inner, rowC = pc + i * m;
                for (int k = 0; k < inner && jStart < m; k++)
                {
                    double aik = rowA[k];
                    double* rowB = pb + k * m;
                    for (int j = jStart; j < m; j++)
                        rowC[j] += aik * rowB[j];
                }
            }
        }
        return c;
    }

    // A 4 × 4 block of C = (4 packed rows of A) × (one packed strip of B).
    // Its own method, so the JIT can give all its registers to the 16 sums.
    static void Kernel(double* x, double* y, int inner, double* c, int rowLength)
    {
        double c00 = 0, c01 = 0, c02 = 0, c03 = 0;
        double c10 = 0, c11 = 0, c12 = 0, c13 = 0;
        double c20 = 0, c21 = 0, c22 = 0, c23 = 0;
        double c30 = 0, c31 = 0, c32 = 0, c33 = 0;
        for (double* end = y + inner * Block; y < end; x += Block, y += Block)
        {
            double b0 = y[0], b1 = y[1], b2 = y[2], b3 = y[3];
            double v = x[0];
            c00 += v * b0; c01 += v * b1; c02 += v * b2; c03 += v * b3;
            v = x[1];
            c10 += v * b0; c11 += v * b1; c12 += v * b2; c13 += v * b3;
            v = x[2];
            c20 += v * b0; c21 += v * b1; c22 += v * b2; c23 += v * b3;
            v = x[3];
            c30 += v * b0; c31 += v * b1; c32 += v * b2; c33 += v * b3;
        }
        c[0] = c00; c[1] = c01; c[2] = c02; c[3] = c03; c += rowLength;
        c[0] = c10; c[1] = c11; c[2] = c12; c[3] = c13; c += rowLength;
        c[0] = c20; c[1] = c21; c[2] = c22; c[3] = c23; c += rowLength;
        c[0] = c30; c[1] = c31; c[2] = c32; c[3] = c33;
    }
}
