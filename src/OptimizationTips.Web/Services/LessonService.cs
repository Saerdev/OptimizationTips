using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.AspNetCore.Components.WebAssembly.Http;
using OptimizationTips.Runtime;

namespace OptimizationTips.Web.Services;

/// <summary>Loads lesson content from wwwroot/lessons and caches it for the session.</summary>
public sealed class LessonService(HttpClient http)
{
    readonly ConcurrentDictionary<string, Task<string>> texts = new();
    readonly ConcurrentDictionary<string, Task<LessonManifest?>> manifests = new();
    Task<IReadOnlyList<LessonManifest>>? all;

    public Task<IReadOnlyList<LessonManifest>> GetAllAsync() => all ??= LoadAllAsync();

    public Task<LessonManifest?> GetAsync(string id) => manifests.GetOrAdd(id, async key =>
    {
        try
        {
            return JsonSerializer.Deserialize<LessonManifest>(await FetchAsync($"lessons/{key}/lesson.json"), LessonJson.Options);
        }
        catch (HttpRequestException)
        {
            return null;
        }
    });

    /// <summary>A file inside a lesson folder, e.g. ("lookup-in-loops", "csharp/level1.cs").</summary>
    public Task<string> GetTextAsync(string id, string path) =>
        texts.GetOrAdd($"{id}/{path}", key => FetchAsync($"lessons/{key}"));

    public Task<string> GetCodeAsync(string id, string language, string file) =>
        GetTextAsync(id, $"{language}/{file}.{Languages.Extension(language)}");

    public Task<string> GetHarnessAsync(string id, string language) => GetCodeAsync(id, language, "harness");

    async Task<IReadOnlyList<LessonManifest>> LoadAllAsync()
    {
        var ids = JsonSerializer.Deserialize<List<string>>(await FetchAsync("lessons/index.json"), LessonJson.Options) ?? [];
        var lessons = await Task.WhenAll(ids.Select(GetAsync));
        // Beginner lessons first, then Intermediate, ...; index.json order within each level (OrderBy is stable).
        return lessons.OfType<LessonManifest>().OrderBy(l => DifficultyRank(l.Difficulty)).ToList();
    }

    public static readonly string[] Difficulties = ["Beginner", "Intermediate", "Advanced"];

    public static int DifficultyRank(string difficulty)
    {
        var i = Array.IndexOf(Difficulties, difficulty);
        return i < 0 ? Difficulties.Length : i;
    }

    // Lesson files aren't fingerprinted, so ask the browser to revalidate them: an unchanged
    // file costs a 304, and an updated lesson is never served stale from the HTTP cache.
    async Task<string> FetchAsync(string url)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.SetBrowserRequestCache(BrowserRequestCache.NoCache);
        using var response = await http.SendAsync(request);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync();
    }
}
