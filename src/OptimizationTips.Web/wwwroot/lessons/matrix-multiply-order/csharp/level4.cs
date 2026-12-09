public static unsafe class Solution
{
    // The weights are quantized: small whole numbers. A 64-bit integer has room for four
    // 16-bit "lanes", so one integer multiply-add works on four outputs at once:
    //   a × (b0 + b1·2¹⁶ + b2·2³² + b3·2⁴⁸) = a·b0 + (a·b1)·2¹⁶ + (a·b2)·2³² + (a·b3)·2⁴⁸
    // That's exact as long as no lane's running sum leaves -32768..32767. So the kernel works
    // through k in chunks short enough to guarantee that, and empties the lanes into C after each.
    const int Rows = 4, Groups = 4, Lane = 16, Cols = Groups * 4;   // a 4 × 16 block of C per kernel
    const long LaneMax = (1L << (Lane - 1)) - 1;                     // 32767

    public static double[,] Multiply(double[,] a, double[,] b)
    {
        int n = a.GetLength(0), inner = b.GetLength(0), m = b.GetLength(1);
        int fullRows = n / Rows * Rows, fullCols = m / Cols * Cols;
        var c = new double[n, m];
        var packedA = new long[fullRows * inner];
        var strip = new long[inner * Groups];   // 16 columns of B as 4 integers per row (32 KB)

        fixed (double* pa = a, pb = b, pc = c)
        fixed (long* packA = packedA, packB = strip)
        {
            // How long a chunk can be: |a·b| ≤ maxA·maxB per step. We allow B values as large as
            // A's (and usually more), and pick a power of two so the chunks divide k evenly.
            long maxA = LargestWholeNumber(pa, n * inner);
            if (maxA < 0) return Fallback(a, b);
            int chunk = 1;
            while (chunk * 2 <= inner && chunk * 2 * maxA * maxA <= LaneMax) chunk *= 2;
            long maxB = LaneMax / (chunk * Math.Max(1, maxA));

            // Pack A once as integers, 4 rows side by side (as in level 3).
            for (int i0 = 0; i0 < fullRows; i0 += Rows)
                for (int r = 0; r < Rows; r++)
                {
                    double* rowA = pa + (i0 + r) * inner;
                    long* to = packA + i0 * inner + r;
                    for (int k = 0; k < inner; k++)
                        to[k * Rows] = (long)rowA[k];
                }

            long outside = 0;      // gets its sign bit set if any value is outside -maxB..maxB
            double fraction = 0;   // stays 0 only if every value is a whole number
            for (int j0 = 0; j0 < fullCols; j0 += Cols)
            {
                // Pack 16 columns of B into 4 integers per row, checking each value on the way
                // with plain arithmetic (no ifs, no branches): a whole number within -maxB..maxB?
                long* w = packB;
                for (int k = 0; k < inner; k++, w += Groups)
                {
                    double* r = pb + k * m + j0;
                    for (int g = 0; g < Groups; g++, r += 4)
                    {
                        long v0 = (long)r[0], v1 = (long)r[1], v2 = (long)r[2], v3 = (long)r[3];
                        outside |= (v0 + maxB) | (maxB - v0) | (v1 + maxB) | (maxB - v1)
                                 | (v2 + maxB) | (maxB - v2) | (v3 + maxB) | (maxB - v3);
                        double d0 = r[0] - v0, d1 = r[1] - v1, d2 = r[2] - v2, d3 = r[3] - v3;
                        fraction += d0 * d0 + d1 * d1 + d2 * d2 + d3 * d3;
                        w[g] = v0 + (v1 << Lane) + (v2 << (2 * Lane)) + (v3 << (3 * Lane));
                    }
                }
                if (outside < 0 || fraction != 0) return Fallback(a, b);

                for (int i0 = 0; i0 < fullRows; i0 += Rows)
                    for (int k0 = 0; k0 < inner; k0 += chunk)
                        Kernel(packA + (i0 * inner + k0 * Rows), packB + k0 * Groups,
                               Math.Min(chunk, inner - k0), pc + i0 * m + j0, m);
            }

            // Leftovers with level 2's loop: the last rows when n isn't a multiple of 4,
            // and the last columns when m isn't a multiple of 16.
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

    // One chunk of k for a 4 × 16 block of C: 16 packed sums in registers, 16 integer
    // multiply-adds per step, each one doing the work of four. Then the lanes are added into C.
    static void Kernel(long* x, long* y, int steps, double* c, int rowLength)
    {
        long s00 = 0, s01 = 0, s02 = 0, s03 = 0;
        long s10 = 0, s11 = 0, s12 = 0, s13 = 0;
        long s20 = 0, s21 = 0, s22 = 0, s23 = 0;
        long s30 = 0, s31 = 0, s32 = 0, s33 = 0;
        for (long* end = y + steps * Groups; y < end; x += Rows, y += Groups)
        {
            long b0 = y[0], b1 = y[1], b2 = y[2], b3 = y[3];
            long v = x[0];
            s00 += v * b0; s01 += v * b1; s02 += v * b2; s03 += v * b3;
            v = x[1];
            s10 += v * b0; s11 += v * b1; s12 += v * b2; s13 += v * b3;
            v = x[2];
            s20 += v * b0; s21 += v * b1; s22 += v * b2; s23 += v * b3;
            v = x[3];
            s30 += v * b0; s31 += v * b1; s32 += v * b2; s33 += v * b3;
        }
        AddLanes(c, s00); AddLanes(c + 4, s01); AddLanes(c + 8, s02); AddLanes(c + 12, s03); c += rowLength;
        AddLanes(c, s10); AddLanes(c + 4, s11); AddLanes(c + 8, s12); AddLanes(c + 12, s13); c += rowLength;
        AddLanes(c, s20); AddLanes(c + 4, s21); AddLanes(c + 8, s22); AddLanes(c + 12, s23); c += rowLength;
        AddLanes(c, s30); AddLanes(c + 4, s31); AddLanes(c + 8, s32); AddLanes(c + 12, s33);
    }

    // Split one packed sum into its four lanes and add them to 4 outputs. The low 16 bits,
    // sign-extended, are the first sum; subtract it, shift the next lane down, and repeat.
    static void AddLanes(double* c, long s)
    {
        const int Shift = 64 - Lane;
        long lane = (s << Shift) >> Shift;
        c[0] += lane;
        s = (s - lane) >> Lane;
        lane = (s << Shift) >> Shift;
        c[1] += lane;
        s = (s - lane) >> Lane;
        lane = (s << Shift) >> Shift;
        c[2] += lane;
        c[3] += (s - lane) >> Lane;
    }

    // One forward pass over A: the largest |value|, or -1 if any value is not a whole number.
    static long LargestWholeNumber(double* values, int count)
    {
        double largest = 0;
        bool whole = true;
        for (int i = 0; i < count; i++)
        {
            double x = values[i];
            whole &= x == (long)x;
            largest = Math.Max(largest, Math.Abs(x));
        }
        return whole && largest <= LaneMax ? (long)largest : -1;
    }

    // Not small whole numbers: the packing trick does not apply. Plain i-k-j in doubles.
    static double[,] Fallback(double[,] a, double[,] b)
    {
        int n = a.GetLength(0), inner = b.GetLength(0), m = b.GetLength(1);
        var c = new double[n, m];
        fixed (double* pa = a, pb = b, pc = c)
            for (int i = 0; i < n; i++)
                for (int k = 0; k < inner; k++)
                {
                    double aik = pa[i * inner + k];
                    double* rowB = pb + k * m, rowC = pc + i * m;
                    for (int j = 0; j < m; j++)
                        rowC[j] += aik * rowB[j];
                }
        return c;
    }
}
