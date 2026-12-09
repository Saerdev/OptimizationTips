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
    Task<CurriculumMap>? map;

    /// <summary>Every lesson, in index.json order (which follows the curriculum).</summary>
    public Task<IReadOnlyList<LessonManifest>> GetAllAsync() => all ??= LoadAllAsync();

    /// <summary>The curriculum with every lesson and concept resolved.</summary>
    public Task<CurriculumMap> GetMapAsync() => map ??= LoadMapAsync();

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

    /// <summary>
    /// Every file of a level (or change-request start/reference), as the learner sees them:
    /// one Solution.cs, or a design lesson's files.
    /// </summary>
    public async Task<List<SourceFile>> GetCodeFilesAsync(string id, LessonVariant variant, string language, string file)
    {
        var paths = LessonLayout.CodePaths(variant, language, file);
        var texts = await Task.WhenAll(paths.Select(p => GetTextAsync(id, p.Path)));
        return [.. paths.Select((p, i) => new SourceFile(p.Name, texts[i]))];
    }

    public Task<string> GetHarnessAsync(string id, string language) => GetTextAsync(id, LessonLayout.HarnessPath(language));

    async Task<IReadOnlyList<LessonManifest>> LoadAllAsync()
    {
        var ids = JsonSerializer.Deserialize<List<string>>(await FetchAsync("lessons/index.json"), LessonJson.Options) ?? [];
        var lessons = await Task.WhenAll(ids.Select(GetAsync));
        return lessons.OfType<LessonManifest>().ToList();
    }

    async Task<CurriculumMap> LoadMapAsync()
    {
        var curriculum = JsonSerializer.Deserialize<Curriculum>(await FetchAsync("lessons/curriculum.json"), LessonJson.Options)!;
        var concepts = JsonSerializer.Deserialize<List<Concept>>(await FetchAsync("lessons/concepts.json"), LessonJson.Options)!;
        return new CurriculumMap(curriculum, concepts, await GetAllAsync());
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
