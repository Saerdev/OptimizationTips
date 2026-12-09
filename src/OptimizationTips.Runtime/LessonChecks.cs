using System.Text.Json;

namespace OptimizationTips.Runtime;

/// <summary>
/// The rules every lesson must pass, shared by the test suite and tools/LessonCheck so both
/// judge a lesson the same way. Each check returns a list of problems; empty means it passed.
/// </summary>
public sealed class LessonChecks(string lessonsRoot, Action<string>? log = null)
{
    /// <summary>Lesson levels must each beat the previous one by at least this factor.</summary>
    public const double MinStepSpeedup = 1.05;

    /// <summary>The final level must be at least this much faster than the original.</summary>
    public const double MinFinalSpeedup = 10;

    /// <summary>
    /// A checkpoint or capstone's starting code must take at least this long natively at its default
    /// size. The browser is 7–70x slower than native .NET, depending on the code, so this is only a
    /// floor: the browser selftest is what checks that the starting code takes 4+ seconds there.
    /// </summary>
    public const double MinExerciseBaselineNativeMs = 100;

    /// <summary>A change request's optimized design must still be at least this much faster.</summary>
    public const double MinChangeSpeedup = 5;

    public const int MaxDesignFiles = 3;

    /// <summary>
    /// System.Numerics vector math: Vector2/3/4, Vector&lt;T&gt;, Vector64/128/256/512, Matrix3x2/4x4,
    /// and Quaternion. In the browser's WebAssembly runtime these are slower than the scalar code they
    /// replace (Vector2.DistanceSquared about 55x slower than plain floats, Vector&lt;float&gt; about 2x slower
    /// than a scalar loop), so a lesson that uses them teaches the wrong thing.
    /// </summary>
    static readonly System.Text.RegularExpressions.Regex BrowserSlowVectorTypes =
        new(@"\bVector(2|3|4|64|128|256|512)?\s*[<.(]|\b(Vector(2|3|4|64|128|256|512)|Matrix3x2|Matrix4x4|Quaternion)\b");

    public string Root { get; } = lessonsRoot;

    void Log(string line) => log?.Invoke(line);

    public string Read(string id, string relativePath) => File.ReadAllText(Path.Combine(Root, id, relativePath));
    bool Exists(string id, string relativePath) => File.Exists(Path.Combine(Root, id, relativePath));

    public IReadOnlyList<string> IndexedIds() =>
        JsonSerializer.Deserialize<List<string>>(File.ReadAllText(Path.Combine(Root, "index.json")), LessonJson.Options)!;

    public IEnumerable<string> FolderIds() =>
        Directory.GetDirectories(Root).Select(d => Path.GetFileName(d)!).Order(StringComparer.Ordinal);

    public LessonManifest Manifest(string id) =>
        JsonSerializer.Deserialize<LessonManifest>(Read(id, "lesson.json"), LessonJson.Options)!;

    public Curriculum Curriculum() =>
        JsonSerializer.Deserialize<Curriculum>(File.ReadAllText(Path.Combine(Root, "curriculum.json")), LessonJson.Options)!;

    public IReadOnlyList<Concept> Concepts() =>
        JsonSerializer.Deserialize<List<Concept>>(File.ReadAllText(Path.Combine(Root, "concepts.json")), LessonJson.Options)!;

    // ---------------------------------------------------------------- structure

    /// <summary>Files, levels and metadata of one lesson.</summary>
    public List<string> StructureProblems(string id)
    {
        var problems = new List<string>();
        void Require(bool ok, string message) { if (!ok) problems.Add($"{id}: {message}"); }

        LessonManifest manifest;
        try { manifest = Manifest(id); }
        catch (Exception e) { return [$"{id}: lesson.json does not parse: {e.Message}"]; }

        Require(manifest.Id == id, $"lesson.json id is '{manifest.Id}'");
        Require(manifest.Title.Length > 0 && manifest.Summary.Length > 0 && manifest.Category.Length > 0, "needs a title, summary and category");
        Require(LessonKinds.All.Contains(manifest.Kind), $"unknown kind '{manifest.Kind}'");
        Require(Exists(id, "intro.md"), "intro.md is missing");
        Require(Exists(id, "takeaways.md"), "takeaways.md is missing");
        Require(manifest.Variants.ContainsKey(Languages.CSharp), "every lesson needs C#");
        Require(!manifest.IsExercise || manifest.Target >= MinFinalSpeedup, $"a {manifest.Kind} needs a target speedup of at least {MinFinalSpeedup}");
        Require(manifest.Category != "Game development" || manifest.FrameBudget is { Frames: > 0 }, "game lessons need a frameBudget");
        Require(manifest.Introduces.Count + manifest.Uses.Count > 0, "tag the concepts it introduces or uses");

        var concepts = Concepts().Select(c => c.Id).ToHashSet();
        foreach (var c in manifest.Introduces.Concat(manifest.Uses))
            Require(concepts.Contains(c), $"unknown concept '{c}' (add it to concepts.json)");

        foreach (var (language, variant) in manifest.Variants)
        {
            Require(variant.Sizes.Length > 0 && variant.Sizes.Contains(variant.DefaultSize), $"{language}: defaultSize must be one of sizes");
            var visible = variant.Levels.Where(l => !l.Hidden).ToList();
            var hidden = variant.Levels.Where(l => l.Hidden).ToList();

            if (manifest.IsExercise)
            {
                Require(visible.Count == 1, $"{language}: a {manifest.Kind} shows exactly one level, the starting code");
                Require(hidden.Count >= 1 && variant.Levels[0] == visible[0], $"{language}: the starting code comes first, then the hidden reference solution(s)");
            }
            else
            {
                Require(hidden.Count == 0, $"{language}: only checkpoints and capstones have hidden levels");
                Require(variant.Levels.Count >= 3, $"{language}: needs the original plus 2+ optimizations");
            }

            if (manifest.Kind == LessonKinds.Design)
            {
                Require(language == Languages.CSharp || variant.Files is null, $"{language}: design lessons are multi-file C# only");
                Require(variant.Files is { Count: >= 1 and <= MaxDesignFiles }, $"{language}: design lessons list 1–{MaxDesignFiles} files");
            }
            else
            {
                Require(variant.Files is null, $"{language}: only design lessons are split across files");
            }

            Require(Exists(id, LessonLayout.HarnessPath(language)), $"{language}: harness is missing");
            foreach (var level in variant.Levels)
            {
                foreach (var (_, path) in LessonLayout.CodePaths(variant, language, level.File))
                    Require(Exists(id, path), $"{path} is missing");
                Require(Exists(id, $"{language}/{level.File}.md"), $"{language}/{level.File}.md is missing");
            }

            if (language == Languages.CSharp)
            {
                foreach (var file in Directory.EnumerateFiles(Path.Combine(Root, id, language), "*.cs", SearchOption.AllDirectories))
                {
                    var match = BrowserSlowVectorTypes.Match(File.ReadAllText(file));
                    Require(!match.Success,
                        $"{Path.GetRelativePath(Path.Combine(Root, id), file).Replace('\\', '/')} uses {match.Value.TrimEnd('<', '.', '(', ' ')}: " +
                        "System.Numerics vector types run slower than plain scalar code in the browser (see docs/AUTHORING.md)");
                }
            }

            if (manifest.ChangeRequest is { } change && language == Languages.CSharp)
            {
                Require(manifest.Kind == LessonKinds.Design, "only design lessons have a change request");
                Require(change.Starts.Count == 2, "a change request applies to exactly two designs");
                Require(Exists(id, LessonLayout.ChangeHarnessPath(language)), "change/harness.cs is missing");
                Require(Exists(id, LessonLayout.ChangeMarkdownPath(language)), "change/change.md is missing");
                foreach (var start in change.Starts)
                {
                    Require(variant.Levels.Any(l => l.File == start.From), $"change request starts from unknown level '{start.From}'");
                    foreach (var (_, path) in LessonLayout.CodePaths(variant, language, LessonLayout.ChangeReferenceFile(start.Reference)))
                        Require(Exists(id, path), $"{path} is missing");
                }
            }
        }

        return problems;
    }

    /// <summary>index.json, curriculum.json and concepts.json agree with the lesson folders.</summary>
    public List<string> CurriculumProblems()
    {
        var problems = new List<string>();
        var folders = FolderIds().ToHashSet();
        var indexed = IndexedIds();
        foreach (var id in folders.Except(indexed)) problems.Add($"index.json: '{id}' has a folder but isn't listed");
        foreach (var id in indexed.Except(folders)) problems.Add($"index.json: '{id}' is listed but has no folder");

        var curriculum = Curriculum();
        var placed = curriculum.AllPaths.SelectMany(p => p.LessonIds).ToHashSet();
        foreach (var path in curriculum.AllPaths)
        {
            if (path.Units.Count == 0) problems.Add($"curriculum: {path.Id} has no units");
            foreach (var id in path.LessonIds.Where(i => !folders.Contains(i)))
                problems.Add($"curriculum: {path.Id} lists '{id}', which has no folder");
            foreach (var dupe in path.LessonIds.GroupBy(i => i).Where(g => g.Count() > 1))
                problems.Add($"curriculum: {path.Id} lists '{dupe.Key}' twice");
        }
        foreach (var id in folders.Where(f => !placed.Contains(f)))
            problems.Add($"curriculum: '{id}' isn't in any stage or track");

        // A lesson is taught in exactly one place in the shared trunk, but can be shared by any number of tracks.
        foreach (var dupe in curriculum.Stages.SelectMany(s => s.LessonIds).GroupBy(i => i).Where(g => g.Count() > 1))
            problems.Add($"curriculum: '{dupe.Key}' appears more than once in the foundations");

        var concepts = Concepts();
        foreach (var dupe in concepts.GroupBy(c => c.Id).Where(g => g.Count() > 1))
            problems.Add($"concepts.json: '{dupe.Key}' is defined twice");
        var introduced = folders.Where(f => File.Exists(Path.Combine(Root, f, "lesson.json")))
            .SelectMany(f => Manifest(f).Introduces).ToHashSet();
        foreach (var c in concepts.Where(c => !introduced.Contains(c.Id)))
            problems.Add($"concepts.json: no lesson introduces '{c.Id}'");
        return problems;
    }

    // ---------------------------------------------------------------- C# behaviour

    public sealed record LevelTiming(string File, string Title, bool Hidden, double MedianMs, int Samples, long Iterations);

    /// <summary>Compiles every level, checks they agree, then benchmarks them at the default size.</summary>
    public async Task<(List<string> Problems, List<LevelTiming> Timings)> CSharpProblemsAsync(string id, bool timings = true)
    {
        var problems = new List<string>();
        var manifest = Manifest(id);
        var variant = manifest.Variants[Languages.CSharp];
        var harness = Read(id, LessonLayout.HarnessPath(Languages.CSharp));

        // 1. Compiles with zero warnings, and every level describes the same result at the smallest size.
        var programs = new List<LessonProgram>();
        string? expected = null;
        foreach (var level in variant.Levels)
        {
            var (program, compileProblems) = Compile(id, variant, level.File, harness, requireNoWarnings: true);
            problems.AddRange(compileProblems);
            if (program is null) return (problems, []);
            programs.Add(program);

            var result = await Benchmark.RunAsync(program, variant.Sizes[0], new BenchmarkOptions { SingleRun = true });
            Log($"{level.File,-10} n={variant.Sizes[0]}: {result.Description}");
            expected ??= result.Description;
            if (expected != result.Description)
                problems.Add($"{id}/{level.File} disagrees with level 1 at n={variant.Sizes[0]}:\n  {result.Description}\n  {expected}");
        }

        if (manifest.ChangeRequest is not null)
            problems.AddRange(await ChangeRequestCompileProblemsAsync(id, manifest, variant));

        if (!timings || problems.Count > 0) return (problems, []);

        // 2. Each lesson level is faster than the one before; the last is 10x (and the target) faster.
        var times = new List<LevelTiming>();
        for (var i = 0; i < variant.Levels.Count; i++)
        {
            var level = variant.Levels[i];
            var r = await Benchmark.RunAsync(programs[i], variant.DefaultSize);
            times.Add(new LevelTiming(level.File, level.Title, level.Hidden, r.MedianMs, r.Samples, r.Iterations));
            Log($"{level.File,-10} {r.MedianMs,10:F3} ms  {times[0].MedianMs / r.MedianMs,8:F1}x  ({r.Samples} samples, {r.Iterations} runs)  {level.Title}");
        }

        if (manifest.IsExercise)
        {
            if (times[0].MedianMs < MinExerciseBaselineNativeMs)
                problems.Add($"{id}: the starting code takes {times[0].MedianMs:F0} ms natively at n={variant.DefaultSize}; a {manifest.Kind} needs ≥ {MinExerciseBaselineNativeMs} ms so it takes seconds in the browser");
            var best = times.Skip(1).Min(t => t.MedianMs);
            var need = Math.Max(manifest.Target, MinFinalSpeedup);
            if (times[0].MedianMs / best < need)
                problems.Add($"{id}: the reference solution is only {times[0].MedianMs / best:F1}x faster; the target is {need}x");
        }
        else
        {
            for (var i = 1; i < times.Count; i++)
                if (times[i - 1].MedianMs / times[i].MedianMs < MinStepSpeedup)
                    problems.Add($"{id}: {times[i].File} ({times[i].MedianMs:F3} ms) is not faster than {times[i - 1].File} ({times[i - 1].MedianMs:F3} ms)");
            var speedup = times[0].MedianMs / times[^1].MedianMs;
            if (speedup < MinFinalSpeedup)
                problems.Add($"{id}: the final level is only {speedup:F1}x faster than the original");
        }

        if (manifest.ChangeRequest is not null)
            problems.AddRange(await ChangeRequestTimingProblemsAsync(id, manifest, variant));

        return (problems, times);
    }

    async Task<List<string>> ChangeRequestCompileProblemsAsync(string id, LessonManifest manifest, LessonVariant variant)
    {
        var problems = new List<string>();
        var change = manifest.ChangeRequest!;
        var harness = Read(id, LessonLayout.ChangeHarnessPath(Languages.CSharp));
        string? expected = null;
        foreach (var start in change.Starts)
        {
            // The learner's starting point must compile against the new harness (its result may differ).
            var (_, startProblems) = Compile(id, variant, start.From, harness, requireNoWarnings: false, label: $"change from {start.From}");
            problems.AddRange(startProblems);

            var (reference, refProblems) = Compile(id, variant, LessonLayout.ChangeReferenceFile(start.Reference), harness, requireNoWarnings: true);
            problems.AddRange(refProblems);
            if (reference is null) continue;
            var result = await Benchmark.RunAsync(reference, variant.Sizes[0], new BenchmarkOptions { SingleRun = true });
            Log($"change/{start.Reference,-10} n={variant.Sizes[0]}: {result.Description}");
            expected ??= result.Description;
            if (expected != result.Description)
                problems.Add($"{id}: change reference {start.Reference} disagrees with the first:\n  {result.Description}\n  {expected}");
        }
        return problems;
    }

    async Task<List<string>> ChangeRequestTimingProblemsAsync(string id, LessonManifest manifest, LessonVariant variant)
    {
        var change = manifest.ChangeRequest!;
        var harness = Read(id, LessonLayout.ChangeHarnessPath(Languages.CSharp));
        var times = new List<double>();
        foreach (var start in change.Starts)
        {
            var (reference, _) = Compile(id, variant, LessonLayout.ChangeReferenceFile(start.Reference), harness, requireNoWarnings: true);
            var r = await Benchmark.RunAsync(reference!, variant.DefaultSize);
            times.Add(r.MedianMs);
            Log($"change/{start.Reference,-10} {r.MedianMs,10:F3} ms  {start.Label}");
        }
        var speedup = times[0] / times[^1];
        return speedup >= MinChangeSpeedup ? [] :
            [$"{id}: after the change request the optimized design is only {speedup:F1}x faster (needs {MinChangeSpeedup}x)"];
    }

    (LessonProgram? Program, List<string> Problems) Compile(
        string id, LessonVariant variant, string file, string harness, bool requireNoWarnings, string? label = null)
    {
        label ??= file;
        var sources = LessonLayout.CodePaths(variant, Languages.CSharp, file)
            .Select(f => new SourceFile(f.Name, Read(id, f.Path)))
            .Append(new SourceFile(LessonLayout.HarnessFileName(Languages.CSharp), harness))
            .ToList();
        var outcome = CSharpCompiler.Compile(sources);
        if (!outcome.Success)
            return (null, [$"{id}/{label} failed to compile:\n{string.Join("\n", outcome.Diagnostics)}"]);
        if (requireNoWarnings && outcome.Diagnostics.Count > 0)
            return (null, [$"{id}/{label} has warnings:\n{string.Join("\n", outcome.Diagnostics)}"]);
        try
        {
            return (LessonProgram.Load(outcome.Assembly!), []);
        }
        catch (Exception e)
        {
            return (null, [$"{id}/{label}: {e.Message}"]);
        }
    }
}
