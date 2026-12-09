using System.Text.Json;

namespace OptimizationTips.Runtime;

/// <summary>
/// lessons/&lt;id&gt;/lesson.json. Each lesson folder also holds:
///   intro.md, takeaways.md                     (shared by all languages)
///   &lt;language&gt;/harness.(cs|js)              (builds input data, calls the solution)
///   &lt;language&gt;/&lt;level.File&gt;.(cs|js|md)        (the code for each level and its explanation)
/// A design lesson (<see cref="LessonVariant.Files"/> set) keeps each level's code in a folder instead:
///   &lt;language&gt;/&lt;level.File&gt;/&lt;file name&gt;      (one file per entry in Files)
/// </summary>
public sealed class LessonManifest
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Summary { get; set; } = "";
    public string Category { get; set; } = "";

    /// <summary>Legacy label from before the curriculum; no longer shown.</summary>
    public string Difficulty { get; set; } = "";

    /// <summary>"lesson" (default), "design", "checkpoint" or "capstone". See <see cref="LessonKinds"/>.</summary>
    public string Kind { get; set; } = LessonKinds.Lesson;

    /// <summary>Concept ids (concepts.json) this lesson teaches for the first time.</summary>
    public List<string> Introduces { get; set; } = [];

    /// <summary>Concept ids this lesson relies on; lessons that introduce them are its prerequisites.</summary>
    public List<string> Uses { get; set; } = [];

    /// <summary>Game lessons: show times against the 60 fps frame budget too.</summary>
    public FrameBudget? FrameBudget { get; set; }

    /// <summary>A warning shown above the lesson (markdown), e.g. about threading in the browser.</summary>
    public string? Notice { get; set; }

    /// <summary>Checkpoints and capstones: the speedup the learner should reach.</summary>
    public double Target { get; set; }

    /// <summary>Some design lessons end with a feature request applied to two of the designs.</summary>
    public ChangeRequest? ChangeRequest { get; set; }

    public Dictionary<string, LessonVariant> Variants { get; set; } = [];

    public bool IsExercise => Kind is LessonKinds.Checkpoint or LessonKinds.Capstone;
}

public static class LessonKinds
{
    public const string Lesson = "lesson";
    public const string Design = "design";
    public const string Checkpoint = "checkpoint";
    public const string Capstone = "capstone";

    public static readonly string[] All = [Lesson, Design, Checkpoint, Capstone];

    public static string DisplayName(string kind) => kind switch
    {
        Design => "Design",
        Checkpoint => "Checkpoint",
        Capstone => "Capstone",
        _ => "Lesson",
    };
}

public sealed class FrameBudget
{
    /// <summary>How many frames one call to Execute simulates (1 if it all happens within one frame).</summary>
    public int Frames { get; set; } = 1;

    /// <summary>The time a frame may take: 16.6 ms at 60 frames per second.</summary>
    public double BudgetMs { get; set; } = 1000.0 / 60;
}

/// <summary>
/// A feature request applied to two designs from the lesson's levels. Files live in
/// &lt;language&gt;/change/: harness.cs, change.md, and one folder (or file) per start and reference.
/// </summary>
public sealed class ChangeRequest
{
    public string Title { get; set; } = "";

    /// <summary>One entry per design the learner changes, e.g. the original and the final level.</summary>
    public List<ChangeStart> Starts { get; set; } = [];
}

public sealed class ChangeStart
{
    /// <summary>E.g. "Object-oriented design".</summary>
    public string Label { get; set; } = "";

    /// <summary>The level whose code the learner starts from (a level's File, e.g. "level1").</summary>
    public string From { get; set; } = "";

    /// <summary>The worked answer: a folder (or file) name inside &lt;language&gt;/change/.</summary>
    public string Reference { get; set; } = "";
}

public sealed class LessonVariant
{
    /// <summary>Input sizes the user can pick. The test suite checks speedups at <see cref="DefaultSize"/>.</summary>
    public int[] Sizes { get; set; } = [];
    public int DefaultSize { get; set; }

    /// <summary>What the size counts, e.g. "orders".</summary>
    public string SizeLabel { get; set; } = "items";

    /// <summary>
    /// Design lessons only: the file names every level is split into (e.g. "World.cs", "Systems.cs").
    /// Null means one solution file per level.
    /// </summary>
    public List<string>? Files { get; set; }

    public List<LessonLevel> Levels { get; set; } = [];
}

public sealed class LessonLevel
{
    public string Title { get; set; } = "";
    public string File { get; set; } = "";

    /// <summary>Big-O of this level, e.g. "O(n²)".</summary>
    public string Complexity { get; set; } = "";

    /// <summary>Checkpoints and capstones: the reference solution, hidden until the learner reveals it.</summary>
    public bool Hidden { get; set; }

    /// <summary>Design lessons: the types this level is built from, drawn next to the code.</summary>
    public List<DiagramType>? Diagram { get; set; }
}

/// <summary>One box in a level's structure diagram.</summary>
public sealed class DiagramType
{
    public string Name { get; set; } = "";

    /// <summary>"class", "struct", "interface", "array", "record", "enum" or "static".</summary>
    public string Kind { get; set; } = "class";

    public List<string> Members { get; set; } = [];

    /// <summary>A one-line note under the box, e.g. "one per entity, scattered on the heap".</summary>
    public string? Note { get; set; }
}

/// <summary>Where a level's source files live inside the lesson folder.</summary>
public static class LessonLayout
{
    /// <summary>The single file name the learner sees for a one-file level.</summary>
    public static string SolutionFileName(string language) => language == Languages.CSharp ? "Solution.cs" : "solution.js";

    public static string HarnessFileName(string language) => language == Languages.CSharp ? "Harness.cs" : "harness.js";

    /// <summary>The file names a level is made of, in display order.</summary>
    public static IReadOnlyList<string> FileNames(LessonVariant variant, string language) =>
        variant.Files is { Count: > 0 } files ? files : [SolutionFileName(language)];

    /// <summary>
    /// (display name, path relative to the lesson folder) for every file of the code named
    /// <paramref name="file"/>, which is a level's File or, under "change/", a change-request start/reference.
    /// </summary>
    public static IReadOnlyList<(string Name, string Path)> CodePaths(LessonVariant variant, string language, string file)
    {
        if (variant.Files is { Count: > 0 } files)
            return [.. files.Select(name => (name, $"{language}/{file}/{name}"))];
        return [(SolutionFileName(language), $"{language}/{file}.{Languages.Extension(language)}")];
    }

    public static string HarnessPath(string language) => $"{language}/harness.{Languages.Extension(language)}";

    public const string ChangeFolder = "change";
    public static string ChangeHarnessPath(string language) => $"{language}/{ChangeFolder}/harness.{Languages.Extension(language)}";
    public static string ChangeMarkdownPath(string language) => $"{language}/{ChangeFolder}/change.md";
    public static string ChangeReferenceFile(string reference) => $"{ChangeFolder}/{reference}";
}

/// <summary>lessons/curriculum.json: the order lessons are taught in.</summary>
public sealed class Curriculum
{
    /// <summary>The shared trunk everyone takes, in order (Foundations I, Foundations II).</summary>
    public List<CurriculumPath> Stages { get; set; } = [];

    /// <summary>The field-specific branches taken after the last stage.</summary>
    public List<CurriculumPath> Tracks { get; set; } = [];

    public IEnumerable<CurriculumPath> AllPaths => Stages.Concat(Tracks);

    public CurriculumPath? Find(string id) => AllPaths.FirstOrDefault(p => p.Id == id);
}

public sealed class CurriculumPath
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";

    /// <summary>One line, e.g. "Stop doing the same work twice".</summary>
    public string Tagline { get; set; } = "";
    public string Description { get; set; } = "";

    /// <summary>A short word used for styling and icons, e.g. "games".</summary>
    public string Accent { get; set; } = "";
    public List<CurriculumUnit> Units { get; set; } = [];

    public IEnumerable<string> LessonIds => Units.SelectMany(u => u.Lessons);
}

public sealed class CurriculumUnit
{
    public string Title { get; set; } = "";
    public string Summary { get; set; } = "";
    public List<string> Lessons { get; set; } = [];
}

/// <summary>An entry in lessons/concepts.json.</summary>
public sealed class Concept
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Summary { get; set; } = "";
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
