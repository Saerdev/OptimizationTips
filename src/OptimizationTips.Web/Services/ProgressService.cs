using System.Text.Json;
using Microsoft.JSInterop;

namespace OptimizationTips.Web.Services;

/// <summary>
/// What the learner has done, saved in this browser's localStorage (there are no accounts):
/// finished lessons, best speedups on checkpoints and capstones, revealed reference solutions,
/// and the track they're following.
/// </summary>
public sealed class ProgressService(IJSRuntime js)
{
    const string Key = "hotpath.progress.v1";

    sealed class Data
    {
        public HashSet<string> Completed { get; set; } = [];
        public Dictionary<string, double> Best { get; set; } = [];
        public HashSet<string> Revealed { get; set; } = [];
        public string? Track { get; set; }
    }

    Data data = new();
    Task? loading;
    IJSObjectReference? module;

    public event Action? Changed;

    public Task EnsureLoadedAsync() => loading ??= LoadAsync();

    async Task LoadAsync()
    {
        try
        {
            module = await js.InvokeAsync<IJSObjectReference>("import", "./js/storage.js");
            var json = await module.InvokeAsync<string?>("load", Key);
            if (!string.IsNullOrEmpty(json)) data = JsonSerializer.Deserialize<Data>(json) ?? new();
        }
        catch (Exception e) when (e is JSException or JsonException)
        {
            data = new();
        }
    }

    public bool IsComplete(string lessonId) => data.Completed.Contains(lessonId);
    public int CompletedCount(IEnumerable<string> lessonIds) => lessonIds.Count(data.Completed.Contains);
    public double? Best(string lessonId) => data.Best.TryGetValue(lessonId, out var b) ? b : null;
    public bool IsRevealed(string key) => data.Revealed.Contains(key);
    public string? Track => data.Track;

    public Task MarkCompleteAsync(string lessonId) =>
        data.Completed.Add(lessonId) ? SaveAsync() : Task.CompletedTask;

    public Task MarkIncompleteAsync(string lessonId) =>
        data.Completed.Remove(lessonId) ? SaveAsync() : Task.CompletedTask;

    /// <summary>Records a speedup if it beats the previous best. Returns true when it did.</summary>
    public async Task<bool> RecordBestAsync(string lessonId, double speedup)
    {
        if (data.Best.TryGetValue(lessonId, out var best) && best >= speedup) return false;
        data.Best[lessonId] = speedup;
        await SaveAsync();
        return true;
    }

    public Task RevealAsync(string key) => data.Revealed.Add(key) ? SaveAsync() : Task.CompletedTask;

    public Task SetTrackAsync(string? trackId)
    {
        if (data.Track == trackId) return Task.CompletedTask;
        data.Track = trackId;
        return SaveAsync();
    }

    public Task ResetAsync()
    {
        data = new();
        return SaveAsync();
    }

    async Task SaveAsync()
    {
        Changed?.Invoke();
        if (module is null) return;
        try { await module.InvokeVoidAsync("save", Key, JsonSerializer.Serialize(data)); }
        catch (JSException) { }
    }
}
