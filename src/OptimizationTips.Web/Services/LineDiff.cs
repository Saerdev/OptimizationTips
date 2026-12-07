namespace OptimizationTips.Web.Services;

public enum DiffKind { Same, Added, Removed }

public sealed record DiffLine(DiffKind Kind, string Text, int? OldLine, int? NewLine);

/// <summary>Line diff via longest common subsequence. Lesson files are small, so O(n·m) is fine.</summary>
public static class LineDiff
{
    public static List<DiffLine> Compute(string before, string after)
    {
        var a = Split(before);
        var b = Split(after);
        var lcs = new int[a.Length + 1, b.Length + 1];
        for (var i = a.Length - 1; i >= 0; i--)
            for (var j = b.Length - 1; j >= 0; j--)
                lcs[i, j] = Same(a[i], b[j]) ? lcs[i + 1, j + 1] + 1 : Math.Max(lcs[i + 1, j], lcs[i, j + 1]);

        var result = new List<DiffLine>(a.Length + b.Length);
        int x = 0, y = 0;
        while (x < a.Length || y < b.Length)
        {
            if (x < a.Length && y < b.Length && Same(a[x], b[y]))
            {
                result.Add(new DiffLine(DiffKind.Same, b[y], x + 1, y + 1));
                x++; y++;
            }
            else if (y < b.Length && (x == a.Length || lcs[x, y + 1] >= lcs[x + 1, y]))
            {
                result.Add(new DiffLine(DiffKind.Added, b[y], null, y + 1));
                y++;
            }
            else
            {
                result.Add(new DiffLine(DiffKind.Removed, a[x], x + 1, null));
                x++;
            }
        }
        return result;
    }

    static bool Same(string a, string b) => a.TrimEnd() == b.TrimEnd();

    static string[] Split(string text) => text.Replace("\r\n", "\n").TrimEnd('\n').Split('\n');
}
