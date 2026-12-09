using Microsoft.JSInterop;

namespace OptimizationTips.Web.Services;

/// <summary>Runs JavaScript in a Web Worker (see wwwroot/js/jsrunner.worker.js).</summary>
public sealed class JsRunner(IJSRuntime js) : IAsyncDisposable
{
    const int TimeoutMs = 30_000;
    IJSObjectReference? module;

    async Task<IJSObjectReference> Module() =>
        module ??= await js.InvokeAsync<IJSObjectReference>("import", "./js/jsrunner.js");

    public async Task<RunOutcome> RunLessonAsync(string code, string harness, int size, bool singleRun)
    {
        var result = await (await Module()).InvokeAsync<WorkerResult>("run", new
        {
            kind = "lesson",
            code,
            harness,
            size,
            singleRun,
            budgetMs = 500,
            targetSampleMs = 10,
            minSamples = 3,
            maxSamples = 25,
        }, TimeoutMs);
        return result.ToOutcome();
    }

    public async Task<RunOutcome> RunProgramAsync(string code)
    {
        var result = await (await Module()).InvokeAsync<WorkerResult>("run", new { kind = "program", code }, TimeoutMs);
        return result.ToOutcome() with { MedianMs = result.ElapsedMs, FirstRunMs = result.ElapsedMs, Samples = 1, Iterations = 1 };
    }

    public async Task StopAsync()
    {
        if (module is not null) await module.InvokeVoidAsync("stop");
    }

    public async ValueTask DisposeAsync()
    {
        if (module is not null)
        {
            try { await module.DisposeAsync(); } catch (JSDisconnectedException) { }
        }
    }

    sealed class WorkerResult
    {
        public bool Ok { get; set; }
        public double MedianMs { get; set; }
        public double MinMs { get; set; }
        public double FirstRunMs { get; set; }
        public double ElapsedMs { get; set; }
        public int Samples { get; set; }
        public long Iterations { get; set; }
        public string? Description { get; set; }
        public string? Output { get; set; }
        public string? Error { get; set; }
        public int ErrorLine { get; set; }

        public RunOutcome ToOutcome() => new()
        {
            Ok = Ok,
            MedianMs = MedianMs,
            MinMs = MinMs,
            FirstRunMs = FirstRunMs,
            Samples = Samples,
            Iterations = Iterations,
            Description = Description ?? "",
            Output = Output ?? "",
            Error = Error,
            ErrorLines = ErrorLine > 0 ? [("solution.js", ErrorLine)] : [],
        };
    }
}
