using OptimizationTips.Runtime;

namespace OptimizationTips.Web.Services;

/// <summary>One entry point for running code in either language.</summary>
public sealed class CodeRunner(CSharpRunner csharp, JsRunner javascript)
{
    CancellationTokenSource? cancellation;

    /// <summary>Runs a lesson's solution files (one file, or a design lesson's several) against its harness.</summary>
    public Task<RunOutcome> RunLessonAsync(
        string language, IReadOnlyList<SourceFile> files, string harness, int size, StatusCallback status, bool singleRun = false)
    {
        cancellation = new CancellationTokenSource();
        return Guard(() => language == Languages.CSharp
            ? csharp.RunLessonAsync(files, harness, size, singleRun, status, cancellation.Token)
            : javascript.RunLessonAsync(string.Join("\n", files.Select(f => f.Text)), harness, size, singleRun));
    }

    public Task<RunOutcome> RunProgramAsync(string language, string code, StatusCallback status) =>
        Guard(() => language == Languages.CSharp ? csharp.RunProgramAsync(code, status) : javascript.RunProgramAsync(code));

    // A failure in the runner itself is reported in the output panel instead of breaking the page.
    static async Task<RunOutcome> Guard(Func<Task<RunOutcome>> run)
    {
        try
        {
            return await run();
        }
        catch (Exception e)
        {
            return RunOutcome.Failed($"The runner failed: {e.GetType().Name}: {e.Message}");
        }
    }

    public async Task StopAsync()
    {
        cancellation?.Cancel();
        await javascript.StopAsync();
    }
}

/// <summary>One row of a benchmark comparison: a level, the learner's code, or a reference solution.</summary>
public sealed record BenchRow(string Label, string Title, bool Edited, RunOutcome? Outcome);
