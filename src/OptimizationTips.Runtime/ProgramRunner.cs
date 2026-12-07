using System.Diagnostics;
using System.Reflection;

namespace OptimizationTips.Runtime;

public sealed record ProgramRunResult(string ConsoleOutput, double ElapsedMs, string? Error);

/// <summary>Runs a free-form console program (the Playground): top-level statements or a Main method.</summary>
public static class ProgramRunner
{
    public static async Task<ProgramRunResult> RunAsync(Assembly assembly)
    {
        var entry = FindEntryPoint(assembly)
            ?? throw new InvalidOperationException("No entry point: write top-level statements or a static Main method.");

        using var culture = InvariantCultureScope.Enter();
        var output = new BoundedStringWriter(100_000);
        var originalOut = Console.Out;
        Console.SetOut(output);
        Console.SetIn(TextReader.Null);
        var stopwatch = Stopwatch.StartNew();
        try
        {
            var args = entry.GetParameters().Length == 1 ? new object[] { Array.Empty<string>() } : [];
            var value = entry.Invoke(null, args);
            if (value is Task task) await task;
            return new ProgramRunResult(output.ToString(), stopwatch.Elapsed.TotalMilliseconds, null);
        }
        catch (Exception e)
        {
            var inner = e is TargetInvocationException { InnerException: { } i } ? i : e;
            return new ProgramRunResult(output.ToString(), stopwatch.Elapsed.TotalMilliseconds,
                new UserCodeException(inner, "").Format());
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }

    /// <summary>
    /// Prefers the async form of Main: the synchronous wrapper the compiler generates for
    /// <c>async Task Main</c> blocks on the task, and blocking is not allowed in the browser.
    /// </summary>
    static MethodInfo? FindEntryPoint(Assembly assembly)
    {
        var entry = assembly.EntryPoint;
        if (entry is null) return null;
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
        var asyncMain = entry.DeclaringType!
            .GetMethods(flags)
            .FirstOrDefault(m => m != entry && m.Name is "Main" or "<Main>$" && typeof(Task).IsAssignableFrom(m.ReturnType));
        return asyncMain ?? entry;
    }
}
