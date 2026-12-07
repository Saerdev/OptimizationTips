using System.Collections.Immutable;
using System.Diagnostics;
using System.Reflection;
using Basic.Reference.Assemblies;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace OptimizationTips.Runtime;

/// <summary>A source file handed to the compiler. <see cref="Path"/> is what diagnostics report.</summary>
public sealed record SourceFile(string Path, string Text);

public sealed record CompilerDiagnostic(string Id, string Severity, string Message, string File, int Line, int Column)
{
    public bool IsError => Severity == "error";
    public override string ToString() => $"{File}({Line},{Column}): {Severity} {Id}: {Message}";
}

public sealed class CompilationOutcome
{
    public required bool Success { get; init; }
    public Assembly? Assembly { get; init; }
    public required IReadOnlyList<CompilerDiagnostic> Diagnostics { get; init; }
    public required TimeSpan Elapsed { get; init; }
}

/// <summary>
/// Compiles C# with Roslyn entirely in-process. The same code runs natively (tests) and inside
/// Blazor WebAssembly, where the user's code never leaves their browser.
/// </summary>
public static class CSharpCompiler
{
    /// <summary>Usings every snippet gets for free, mirroring a modern SDK project's implicit usings.</summary>
    public const string GlobalUsings = """
        global using System;
        global using System.Collections.Generic;
        global using System.Diagnostics;
        global using System.Globalization;
        global using System.IO;
        global using System.Linq;
        global using System.Runtime.InteropServices;
        global using System.Text;
        global using System.Text.RegularExpressions;
        global using System.Threading;
        global using System.Threading.Tasks;
        """;

    static readonly CSharpParseOptions ParseOptions =
        CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Latest);

    // Reference assemblies ship embedded in Basic.Reference.Assemblies, so no file system is needed
    // (there is none in the browser).
    static readonly Lazy<ImmutableArray<MetadataReference>> References =
        new(() => [.. Net100.References.All.Cast<MetadataReference>()]);

    static int counter;

    public static CompilationOutcome Compile(IEnumerable<SourceFile> sources, bool isExecutable = false)
    {
        var stopwatch = Stopwatch.StartNew();

        var trees = sources
            .Select(s => CSharpSyntaxTree.ParseText(s.Text, ParseOptions, path: s.Path))
            .Append(CSharpSyntaxTree.ParseText(GlobalUsings, ParseOptions, path: "GlobalUsings.g.cs"))
            .ToList();

        var options = new CSharpCompilationOptions(
            isExecutable ? OutputKind.ConsoleApplication : OutputKind.DynamicallyLinkedLibrary,
            optimizationLevel: OptimizationLevel.Release, // benchmarks must measure optimized code
            allowUnsafe: true,
            concurrentBuild: false, // the browser runtime is single-threaded
            nullableContextOptions: NullableContextOptions.Disable);

        var name = $"UserCode{Interlocked.Increment(ref counter)}_{Guid.NewGuid():N}";
        var compilation = CSharpCompilation.Create(name, trees, References.Value, options);

        using var peStream = new MemoryStream();
        var emit = compilation.Emit(peStream);

        var diagnostics = emit.Diagnostics
            .Where(d => d.Severity is DiagnosticSeverity.Error or DiagnosticSeverity.Warning)
            .Where(d => d.Location.SourceTree?.FilePath != "GlobalUsings.g.cs") // unused-using noise
            .OrderByDescending(d => d.Severity)
            .Select(ToDiagnostic)
            .ToList();

        Assembly? assembly = emit.Success ? Assembly.Load(peStream.ToArray()) : null;

        return new CompilationOutcome
        {
            Success = emit.Success,
            Assembly = assembly,
            Diagnostics = diagnostics,
            Elapsed = stopwatch.Elapsed,
        };
    }

    /// <summary>The first compile pays for loading and JIT-ing Roslyn; call this to pay it up front.</summary>
    public static void WarmUp() =>
        Compile([new SourceFile("WarmUp.cs", "static class WarmUp { static int M() => new List<int> { 1 }.Sum(); }")]);

    static CompilerDiagnostic ToDiagnostic(Diagnostic d)
    {
        var span = d.Location.GetMappedLineSpan();
        return new CompilerDiagnostic(
            d.Id,
            d.Severity == DiagnosticSeverity.Error ? "error" : "warning",
            d.GetMessage(),
            string.IsNullOrEmpty(span.Path) ? "" : span.Path,
            span.StartLinePosition.Line + 1,
            span.StartLinePosition.Character + 1);
    }
}
