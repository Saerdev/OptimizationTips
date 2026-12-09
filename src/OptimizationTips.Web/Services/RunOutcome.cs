using OptimizationTips.Runtime;

namespace OptimizationTips.Web.Services;

/// <summary>The result of compiling and timing one piece of code, in either language.</summary>
public sealed record RunOutcome
{
    public bool Ok { get; init; }
    public double MedianMs { get; init; }
    public double MinMs { get; init; }
    public double FirstRunMs { get; init; }
    public int Samples { get; init; }
    public long Iterations { get; init; }
    public string Description { get; init; } = "";
    public string Output { get; init; } = "";
    public string? Error { get; init; }
    public double? CompileMs { get; init; }
    public IReadOnlyList<CompilerDiagnostic> Diagnostics { get; init; } = [];

    /// <summary>1-based lines to mark in the editor gutter, by file name (e.g. "Solution.cs").</summary>
    public IReadOnlyList<(string File, int Line)> ErrorLines { get; init; } = [];

    public IEnumerable<int> ErrorLinesIn(string file) => ErrorLines.Where(e => e.File == file).Select(e => e.Line);

    public static RunOutcome Failed(string error, string output = "") => new() { Ok = false, Error = error, Output = output };
}

/// <summary>Live progress for the status bar while code compiles or runs.</summary>
public delegate void StatusCallback(string message);
