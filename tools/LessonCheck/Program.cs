// Checks lessons with the same rules as the test suite, without rebuilding the tests:
//
//   dotnet run --project tools/LessonCheck -- <lesson-id> [<lesson-id> ...]   structure + compile + agree + timings
//   dotnet run --project tools/LessonCheck -- --no-timings <lesson-id>        skip the benchmarks
//   dotnet run --project tools/LessonCheck -- --curriculum                    index/curriculum/concepts only
//   dotnet run --project tools/LessonCheck -- --all                           every lesson
//
// Exit code 0 means every check passed.
using OptimizationTips.Runtime;

var root = FindLessonsRoot();
var checks = new LessonChecks(root, Console.WriteLine);
var timings = !args.Contains("--no-timings");
var ids = args.Where(a => !a.StartsWith("--")).ToList();
if (args.Contains("--all")) ids = [.. checks.FolderIds()];

var failures = 0;
if (args.Contains("--curriculum") || args.Contains("--all"))
    failures += Report("curriculum", checks.CurriculumProblems());

foreach (var id in ids)
{
    Console.WriteLine($"\n=== {id}");
    if (!args.Contains("--no-structure"))
    {
        var structure = checks.StructureProblems(id);
        if (Report(id + " structure", structure) > 0) { failures++; continue; }
    }
    var (problems, _) = await checks.CSharpProblemsAsync(id, timings);
    failures += Report(id, problems);
}

Console.WriteLine(failures == 0 ? "\nALL PASSED" : $"\n{failures} FAILED");
return failures == 0 ? 0 : 1;

static int Report(string what, List<string> problems)
{
    if (problems.Count == 0) { Console.WriteLine($"PASS {what}"); return 0; }
    Console.WriteLine($"FAIL {what}");
    foreach (var p in problems) Console.WriteLine("  - " + p.Replace("\n", "\n    "));
    return 1;
}

static string FindLessonsRoot()
{
    for (var dir = new DirectoryInfo(Directory.GetCurrentDirectory()); dir is not null; dir = dir.Parent)
        if (File.Exists(Path.Combine(dir.FullName, "OptimizationTips.slnx")))
            return Path.Combine(dir.FullName, "src", "OptimizationTips.Web", "wwwroot", "lessons");
    throw new DirectoryNotFoundException("Run this from inside the repository.");
}
