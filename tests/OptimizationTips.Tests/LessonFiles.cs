using OptimizationTips.Runtime;

namespace OptimizationTips.Tests;

/// <summary>Reads lessons straight from the web app's wwwroot, the same files the site serves.</summary>
public static class LessonFiles
{
    public static readonly string Root = FindLessonsRoot();
    public static readonly LessonChecks Checks = new(Root);

    public static TheoryData<string> All()
    {
        var data = new TheoryData<string>();
        foreach (var id in Checks.FolderIds()) data.Add(id);
        return data;
    }

    public static TheoryData<string> WithLanguage(string language)
    {
        // Every lesson folder, listed in index.json or not (LessonStructureTests checks the index).
        var data = new TheoryData<string>();
        foreach (var id in Checks.FolderIds())
        {
            LessonManifest manifest;
            try { manifest = Checks.Manifest(id); }
            catch { continue; } // reported by the structure test
            if (manifest.Variants.ContainsKey(language)) data.Add(id);
        }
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
