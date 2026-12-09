public static class Solution
{
    // Same arithmetic, loops swapped: i, k, j instead of i, j, k. The inner loop now walks along
    // a row of B and a row of C. And instead of indexing [k, j] (two bounds checks and a multiply
    // per access), it views each row as a Span: the [,] array is one block of memory, row by row.
    public static double[,] Multiply(double[,] a, double[,] b)
    {
        int n = a.GetLength(0), inner = b.GetLength(0), m = b.GetLength(1);
        var c = new double[n, m];
        for (int i = 0; i < n; i++)
        {
            Span<double> rowC = Row(c, i);
            ReadOnlySpan<double> rowA = Row(a, i);
            for (int k = 0; k < inner; k++)
            {
                double aik = rowA[k];
                ReadOnlySpan<double> rowB = Row(b, k);
                for (int j = 0; j < rowC.Length; j++)
                    rowC[j] += aik * rowB[j];
            }
        }
        return c;
    }

    // Row r of a [,] array: the GetLength(1) values that start at [r, 0]. No copy.
    static Span<double> Row(double[,] matrix, int r) =>
        MemoryMarshal.CreateSpan(ref matrix[r, 0], matrix.GetLength(1));
}
