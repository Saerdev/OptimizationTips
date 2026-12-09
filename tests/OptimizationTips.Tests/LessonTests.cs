using OptimizationTips.Runtime;
using Xunit.Abstractions;

[assembly: CollectionBehavior(DisableTestParallelization = true)] // timings need a quiet machine

namespace OptimizationTips.Tests;

public class LessonStructureTests
{
    [Fact]
    public void Index_curriculum_and_concepts_agree_with_the_lesson_folders()
    {
        var problems = LessonFiles.Checks.CurriculumProblems();
        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }

    public static TheoryData<string> AllLessons => LessonFiles.All();

    [Theory, MemberData(nameof(AllLessons))]
    public void Files_levels_and_metadata_are_complete(string id)
    {
        var problems = LessonFiles.Checks.StructureProblems(id);
        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }
}

public class CSharpLessonTests(ITestOutputHelper output)
{
    public static TheoryData<string> Lessons => LessonFiles.WithLanguage(Languages.CSharp);

    /// <summary>
    /// Compiles every level (and change request) with zero warnings, checks every level agrees with the
    /// original, then benchmarks: each level faster than the last and the final one at least 10x faster;
    /// checkpoints and capstones need a slow enough start and a reference that reaches the target.
    /// </summary>
    [Theory, MemberData(nameof(Lessons))]
    public async Task Levels_agree_and_get_faster(string id)
    {
        var checks = new LessonChecks(LessonFiles.Root, output.WriteLine);
        var (problems, _) = await checks.CSharpProblemsAsync(id);
        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }
}
