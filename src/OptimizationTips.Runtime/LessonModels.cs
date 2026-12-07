using System.Text.Json;

namespace OptimizationTips.Runtime;

/// <summary>
/// lessons/&lt;id&gt;/lesson.json. Each lesson folder also holds:
///   intro.md, takeaways.md                     (shared by all languages)
///   &lt;language&gt;/harness.(cs|js)              (builds input data, calls the solution)
///   &lt;language&gt;/&lt;level.File&gt;.(cs|js|md)        (the code for each level and its explanation)
/// </summary>
public sealed class LessonManifest
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Summary { get; set; } = "";
    public string Category { get; set; } = "";
    public string Difficulty { get; set; } = "Beginner";
    public Dictionary<string, LessonVariant> Variants { get; set; } = [];
}

public sealed class LessonVariant
{
    /// <summary>Input sizes the user can pick. The test suite checks speedups at <see cref="DefaultSize"/>.</summary>
    public int[] Sizes { get; set; } = [];
    public int DefaultSize { get; set; }

    /// <summary>What the size counts, e.g. "orders".</summary>
    public string SizeLabel { get; set; } = "items";
    public List<LessonLevel> Levels { get; set; } = [];
}

public sealed class LessonLevel
{
    public string Title { get; set; } = "";
    public string File { get; set; } = "";

    /// <summary>Big-O of this level, e.g. "O(n²)".</summary>
    public string Complexity { get; set; } = "";
}

public static class Languages
{
    public const string CSharp = "csharp";
    public const string JavaScript = "javascript";

    public static string Extension(string language) => language == CSharp ? "cs" : "js";
    public static string DisplayName(string language) => language == CSharp ? "C#" : "JavaScript";
}

public static class LessonJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };
}
