using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Components.WebAssembly.Services;
using OptimizationTips.Runtime;

namespace OptimizationTips.Web.Services;

/// <summary>
/// Compiles and runs C# in the browser. Roslyn and the reference assemblies are large, so they
/// are lazy-loaded the first time someone actually runs C# rather than on page load.
/// </summary>
public sealed class CSharpRunner(LazyAssemblyLoader loader)
{
    static readonly string[] CompilerAssemblies =
    [
        "Microsoft.CodeAnalysis.wasm",
        "Microsoft.CodeAnalysis.CSharp.wasm",
        "Basic.Reference.Assemblies.Net100.wasm",
    ];

    readonly Dictionary<string, (LessonProgram? Program, CompilationOutcome Outcome)> cache = [];
    bool loaded;
    bool warmedUp;

    public bool IsReady => warmedUp;

    public async Task EnsureReadyAsync(StatusCallback status)
    {
        if (!loaded)
        {
            status("Downloading the C# compiler (first run only)…");
            await Repaint();
            if (!OperatingSystem.IsBrowser()) { loaded = true; }
            else
            {
                await loader.LoadAssembliesAsync(CompilerAssemblies);
                loaded = true;
            }
        }
        if (!warmedUp)
        {
            status("Starting the C# compiler (first run only, a few seconds)…");
            await Repaint();
            WarmUpCompiler();
            warmedUp = true;
        }
    }

    public async Task<RunOutcome> RunLessonAsync(
        IReadOnlyList<SourceFile> files, string harness, int size, bool singleRun, StatusCallback status, CancellationToken cancellation)
    {
        await EnsureReadyAsync(status);

        var key = Hash(string.Join("\0", files.Select(f => f.Path + "\0" + f.Text)) + "\0" + harness);
        var userFiles = files.Select(f => f.Path).ToHashSet();
        double? compileMs = null;
        if (!cache.TryGetValue(key, out var compiled))
        {
            status("Compiling…");
            await Repaint();
            var outcome = Compile([.. files, new SourceFile(LessonLayout.HarnessFileName(Languages.CSharp), harness)]);
            compileMs = outcome.Elapsed.TotalMilliseconds;
            LessonProgram? program = null;
            string? loadError = null;
            if (outcome.Success)
            {
                try { program = LessonProgram.Load(outcome.Assembly!); }
                catch (Exception e) { loadError = e.Message; }
            }
            if (loadError is not null)
                return RunOutcome.Failed(loadError) with { Diagnostics = outcome.Diagnostics, CompileMs = compileMs };

            compiled = (program, outcome);
            cache[key] = compiled;
        }

        var diagnostics = compiled.Outcome.Diagnostics.Where(d => userFiles.Contains(d.File) || d.IsError).ToList();
        if (compiled.Program is null)
        {
            return new RunOutcome
            {
                Ok = false,
                Error = "Compilation failed.",
                Diagnostics = diagnostics,
                CompileMs = compileMs,
                ErrorLines = diagnostics.Where(d => d.IsError && userFiles.Contains(d.File)).Select(d => (d.File, d.Line)).Distinct().ToList(),
            };
        }

        status("Running…");
        await Repaint();
        try
        {
            var result = await Benchmark.RunAsync(compiled.Program, size, new BenchmarkOptions
            {
                SingleRun = singleRun,
                Yield = Repaint,
            }, cancellation);
            return new RunOutcome
            {
                Ok = true,
                MedianMs = result.MedianMs,
                MinMs = result.MinMs,
                FirstRunMs = result.FirstRunMs,
                Samples = result.Samples,
                Iterations = result.Iterations,
                Description = result.Description,
                Output = result.ConsoleOutput,
                Diagnostics = diagnostics,
                CompileMs = compileMs,
            };
        }
        catch (UserCodeException e)
        {
            return RunOutcome.Failed(e.Format(), e.ConsoleOutput) with { Diagnostics = diagnostics, CompileMs = compileMs };
        }
        catch (OperationCanceledException)
        {
            return RunOutcome.Failed("Stopped.");
        }
    }

    public async Task<RunOutcome> RunProgramAsync(string code, StatusCallback status)
    {
        await EnsureReadyAsync(status);
        status("Compiling…");
        await Repaint();
        var outcome = Compile([new SourceFile("Program.cs", code)], isExecutable: true);
        var errorLines = outcome.Diagnostics.Where(d => d.IsError).Select(d => (d.File, d.Line)).Distinct().ToList();
        if (!outcome.Success)
        {
            return new RunOutcome
            {
                Ok = false, Error = "Compilation failed.", Diagnostics = outcome.Diagnostics,
                CompileMs = outcome.Elapsed.TotalMilliseconds, ErrorLines = errorLines,
            };
        }

        status("Running…");
        await Repaint();
        var run = await ProgramRunner.RunAsync(outcome.Assembly!);
        return new RunOutcome
        {
            Ok = run.Error is null,
            Error = run.Error,
            Output = run.ConsoleOutput,
            MedianMs = run.ElapsedMs,
            FirstRunMs = run.ElapsedMs,
            Samples = 1,
            Iterations = 1,
            Diagnostics = outcome.Diagnostics,
            CompileMs = outcome.Elapsed.TotalMilliseconds,
        };
    }

    // Every call into CSharpCompiler goes through these non-inlined methods. The WebAssembly
    // interpreter resolves the types a method touches when it first runs that method; if an async
    // method mentioned CSharpCompiler directly, Roslyn types would be resolved, and fail to load,
    // before LoadAssembliesAsync had downloaded them.
    [MethodImpl(MethodImplOptions.NoInlining)]
    static void WarmUpCompiler() => CSharpCompiler.WarmUp();

    [MethodImpl(MethodImplOptions.NoInlining)]
    static CompilationOutcome Compile(SourceFile[] sources, bool isExecutable = false) =>
        CSharpCompiler.Compile(sources, isExecutable);

    // C# runs on the UI thread in the browser: give it a moment to paint status changes.
    static Task Repaint() => Task.Delay(1);

    static string Hash(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
}
