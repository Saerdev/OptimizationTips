using System.Text.Json;
using OptimizationTips.Runtime;

namespace OptimizationTips.Tests;

/// <summary>Reads lessons straight from the web app's wwwroot, the same files the site serves.</summary>
public static class LessonFiles
{
    public static readonly string Root = FindLessonsRoot();

    public static IReadOnlyList<string> IndexedIds()
    {
        var json = File.ReadAllText(Path.Combine(Root, "index.json"));
        return JsonSerializer.Deserialize<List<string>>(json, LessonJson.Options)!;
    }

    public static IEnumerable<string> FolderIds() =>
        Directory.GetDirectories(Root).Select(d => Path.GetFileName(d)!).Order();

    public static LessonManifest Manifest(string id)
    {
        var json = File.ReadAllText(Path.Combine(Root, id, "lesson.json"));
        return JsonSerializer.Deserialize<LessonManifest>(json, LessonJson.Options)!;
    }

    public static string Read(string id, params string[] parts) =>
        File.ReadAllText(Path.Combine([Root, id, .. parts]));

    public static TheoryData<string> WithLanguage(string language)
    {
        // Every lesson folder, listed in index.json or not (LessonStructureTests checks the index).
        var data = new TheoryData<string>();
        foreach (var id in FolderIds())
            if (Manifest(id).Variants.ContainsKey(language))
                data.Add(id);
        return data;
    }

    static string FindLessonsRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "OptimizationTips.slnx")))
                return Path.Combine(dir.FullName, "src", "OptimizationTips.Web", "wwwroot", "lessons");
        }
        throw new DirectoryNotFoundException("Could not find the repository root (OptimizationTips.slnx).");
    }
}
