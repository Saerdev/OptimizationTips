using System.Text.Json;
using Microsoft.JSInterop;

namespace OptimizationTips.Web.Services;

/// <summary>
/// Crash recovery for C# runs. C# runs on the page's own thread, so an infinite loop freezes the
/// tab until the learner closes it or the browser offers to stop the page. Before every C# run we
/// write a "run in progress" marker and a snapshot of the learner's code to localStorage, and
/// remove both when the run returns. If the app starts and the marker is still there, the last run
/// never finished: we put the code back and show a notice instead of losing the learner's work.
/// </summary>
public sealed class RunGuard(IJSRuntime js, AppState state)
{
    const string MarkerKey = "hotpath.run.v1";
    const string CodeKey = "hotpath.run-code.v1";

    public sealed record InterruptedRun(string Title, string Href);

    sealed class CodeSnapshot
    {
        public Dictionary<string, string> Edits { get; set; } = [];
        public Dictionary<string, string> Drafts { get; set; } = [];
    }

    Task? loading;
    IJSObjectReference? module;

    /// <summary>The run that was still going when the page was last closed, if any.</summary>
    public InterruptedRun? Interrupted { get; private set; }

    public event Action? Changed;

    public Task EnsureLoadedAsync() => loading ??= LoadAsync();

    async Task LoadAsync()
    {
        try
        {
            module = await js.InvokeAsync<IJSObjectReference>("import", "./js/storage.js");
            var marker = await module.InvokeAsync<string?>("load", MarkerKey);
            var code = await module.InvokeAsync<string?>("load", CodeKey);
            await module.InvokeVoidAsync("remove", MarkerKey);
            await module.InvokeVoidAsync("remove", CodeKey);
            if (string.IsNullOrEmpty(marker)) return; // a clean exit: the snapshot (if any) is stale

            Interrupted = JsonSerializer.Deserialize<InterruptedRun>(marker);
            if (!string.IsNullOrEmpty(code) && JsonSerializer.Deserialize<CodeSnapshot>(code) is { } snapshot)
            {
                foreach (var (k, v) in snapshot.Edits) state.Edits.TryAdd(k, v);
                foreach (var (k, v) in snapshot.Drafts) state.Drafts.TryAdd(k, v);
            }
        }
        catch (Exception e) when (e is JSException or JsonException)
        {
            // Storage unavailable or garbled: recovery is best-effort and must never break the page.
        }
    }

    /// <summary>Call right before a run. Only C# runs block the page; JavaScript runs in a worker.</summary>
    public async Task BeginAsync(string language, string title, string href)
    {
        if (language != OptimizationTips.Runtime.Languages.CSharp) return;
        await EnsureLoadedAsync();
        if (module is null) return;
        var snapshot = new CodeSnapshot
        {
            Edits = state.Edits.Where(e => e.Value.Length > 0).ToDictionary(),
            Drafts = new(state.Drafts),
        };
        try
        {
            await module.InvokeVoidAsync("save", CodeKey, JsonSerializer.Serialize(snapshot));
            await module.InvokeVoidAsync("save", MarkerKey, JsonSerializer.Serialize(new InterruptedRun(title, href)));
        }
        catch (JSException) { }
    }

    /// <summary>Call when the run returns, however it ended.</summary>
    public async Task EndAsync()
    {
        if (module is null) return;
        try
        {
            await module.InvokeVoidAsync("remove", MarkerKey);
            await module.InvokeVoidAsync("remove", CodeKey);
        }
        catch (JSException) { }
    }

    public void Dismiss()
    {
        Interrupted = null;
        Changed?.Invoke();
    }
}
