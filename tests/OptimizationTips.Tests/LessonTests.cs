using OptimizationTips.Runtime;
using Xunit.Abstractions;

[assembly: CollectionBehavior(DisableTestParallelization = true)] // timings need a quiet machine

namespace OptimizationTips.Tests;

public class LessonStructureTests
{
    [Fact]
    public void Index_lists_every_lesson_folder()
    {
        Assert.Equal(LessonFiles.FolderIds(), LessonFiles.IndexedIds().Order());
    }

    [Fact]
    public void Every_referenced_file_exists_and_every_lesson_has_enough_levels()
    {
        foreach (var id in LessonFiles.FolderIds())
        {
            var manifest = LessonFiles.Manifest(id);
            Assert.Equal(id, manifest.Id);
            Assert.True(File.Exists(Path.Combine(LessonFiles.Root, id, "intro.md")), $"{id}: intro.md");
            Assert.True(File.Exists(Path.Combine(LessonFiles.Root, id, "takeaways.md")), $"{id}: takeaways.md");
            Assert.True(manifest.Variants.ContainsKey(Languages.CSharp), $"{id}: every lesson needs C#");

            foreach (var (language, variant) in manifest.Variants)
            {
                var ext = Languages.Extension(language);
                Assert.True(variant.Levels.Count >= 3, $"{id}/{language}: needs the original plus 2+ optimizations");
                Assert.Contains(variant.DefaultSize, variant.Sizes);
                Assert.True(File.Exists(Path.Combine(LessonFiles.Root, id, language, $"harness.{ext}")), $"{id}/{language}: harness");
                foreach (var level in variant.Levels)
                {
                    Assert.True(File.Exists(Path.Combine(LessonFiles.Root, id, language, $"{level.File}.{ext}")), $"{id}/{language}/{level.File}.{ext}");
                    Assert.True(File.Exists(Path.Combine(LessonFiles.Root, id, language, $"{level.File}.md")), $"{id}/{language}/{level.File}.md");
                }
            }
        }
    }
}

public class CSharpLessonTests(ITestOutputHelper output)
{
    public static TheoryData<string> Lessons => LessonFiles.WithLanguage(Languages.CSharp);

    [Theory, MemberData(nameof(Lessons))]
    public async Task Every_level_compiles_without_warnings_and_matches_the_original(string id)
    {
        var variant = LessonFiles.Manifest(id).Variants[Languages.CSharp];
        string? expected = null;
        foreach (var level in variant.Levels)
        {
            var program = Compile(id, level);
            var result = await Benchmark.RunAsync(program, variant.Sizes[0], new BenchmarkOptions { SingleRun = true });
            output.WriteLine($"{level.File}: {result.Description}");
            expected ??= result.Description;
            Assert.True(expected == result.Description, $"{level.File} disagrees with level 1:\n  {result.Description}\n  {expected}");
        }
    }

    [Theory, MemberData(nameof(Lessons))]
    public async Task Each_level_is_faster_and_the_last_is_at_least_10x_faster(string id)
    {
        var variant = LessonFiles.Manifest(id).Variants[Languages.CSharp];
        var times = new List<double>();
        foreach (var level in variant.Levels)
        {
            var result = await Benchmark.RunAsync(Compile(id, level), variant.DefaultSize);
            times.Add(result.MedianMs);
            output.WriteLine($"{level.File,-8} {result.MedianMs,10:F3} ms  {times[0] / result.MedianMs,7:F1}x  ({result.Samples} samples, {result.Iterations} runs)  {level.Title}");
        }

        for (var i = 1; i < times.Count; i++)
            Assert.True(times[i - 1] / times[i] >= 1.05, $"level{i + 1} ({times[i]:F3} ms) is not faster than level{i} ({times[i - 1]:F3} ms)");

        var speedup = times[0] / times[^1];
        Assert.True(speedup >= 10, $"Final level is only {speedup:F1}x faster than the original.");
    }

    static LessonProgram Compile(string id, LessonLevel level)
    {
        var outcome = CSharpCompiler.Compile(
        [
            new SourceFile("Solution.cs", LessonFiles.Read(id, Languages.CSharp, level.File + ".cs")),
            new SourceFile("Harness.cs", LessonFiles.Read(id, Languages.CSharp, "harness.cs")),
        ]);
        Assert.True(outcome.Success, $"{id}/{level.File} failed to compile:\n{string.Join("\n", outcome.Diagnostics)}");
        Assert.True(outcome.Diagnostics.Count == 0, $"{id}/{level.File} has warnings:\n{string.Join("\n", outcome.Diagnostics)}");
        return LessonProgram.Load(outcome.Assembly!);
    }
}
