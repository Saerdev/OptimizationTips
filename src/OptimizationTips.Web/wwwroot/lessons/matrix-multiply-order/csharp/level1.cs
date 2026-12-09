public static class Solution
{
    // C = A × B. Each output C[i, j] is the dot product of row i of A with column j of B,
    // exactly like the formula in the textbook.
    public static double[,] Multiply(double[,] a, double[,] b)
    {
        int n = a.GetLength(0), inner = b.GetLength(0), m = b.GetLength(1);
        var c = new double[n, m];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < m; j++)
            {
                double sum = 0;
                for (int k = 0; k < inner; k++)
                    sum += a[i, k] * b[k, j];
                c[i, j] = sum;
            }
        }
        return c;
    }
}
