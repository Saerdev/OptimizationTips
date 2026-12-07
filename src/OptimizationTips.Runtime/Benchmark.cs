using System.Diagnostics;
using System.Globalization;

namespace OptimizationTips.Runtime;

public sealed class BenchmarkOptions
{
    /// <summary>Roughly how long to spend measuring after the first run.</summary>
    public double TimeBudgetMs { get; init; } = 500;

    /// <summary>Fast code is run in batches so each sample is at least this long (timer resolution).</summary>
    public double TargetSampleMs { get; init; } = 10;

    public int MinSamples { get; init; } = 3;
    public int MaxSamples { get; init; } = 25;

    /// <summary>Skip the timed loop and report only the first run (used by "Run" as opposed to "Benchmark").</summary>
    public bool SingleRun { get; init; }

    /// <summary>Called between samples. In the browser this lets the UI repaint.</summary>
    public Func<Task>? Yield { get; init; }
}

public sealed record BenchmarkResult(
    double MedianMs,
    double MinMs,
    double FirstRunMs,
    int Samples,
    long Iterations,
    string Description,
    string ConsoleOutput);

public static class Benchmark
{
    public static async Task<BenchmarkResult> RunAsync(
        LessonProgram program, int size, BenchmarkOptions? options = null, CancellationToken cancellation = default)
    {
        options ??= new BenchmarkOptions();
        using var culture = InvariantCultureScope.Enter();
        var output = new BoundedStringWriter(20_000);
        var originalOut = Console.Out;

        try
        {
            Console.SetIn(TextReader.Null);
            Console.SetOut(output);

            // First run: its console output and result are what the user sees.
            var input = program.Setup(size);
            var stopwatch = Stopwatch.StartNew();
            var result = await program.ExecuteAsync(input);
            var firstMs = stopwatch.Elapsed.TotalMilliseconds;
            var description = program.Describe(result);

            Console.SetOut(TextWriter.Null);
            var samples = new List<double>();
            long iterations = 1;

            if (options.SingleRun || firstMs >= options.TimeBudgetMs)
            {
                samples.Add(firstMs); // slow enough that JIT warm-up is noise
            }
            else
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                var perIteration = Math.Max(firstMs, 0.0005);
                var total = Stopwatch.StartNew();

                while (samples.Count < options.MaxSamples &&
                       (total.Elapsed.TotalMilliseconds < options.TimeBudgetMs || samples.Count < options.MinSamples))
                {
                    cancellation.ThrowIfCancellationRequested();
                    var batch = (int)Math.Clamp(Math.Ceiling(options.TargetSampleMs / perIteration), 1, 1_000_000);

                    // Code that mutates its input gets a fresh copy per call; building it is not timed.
                    var inputs = program.MutatesInput
                        ? Enumerable.Range(0, batch).Select(_ => program.Setup(size)).ToArray()
                        : null;

                    stopwatch.Restart();
                    for (var i = 0; i < batch; i++)
                        await program.ExecuteAsync(inputs is null ? input : inputs[i]);
                    var elapsed = stopwatch.Elapsed.TotalMilliseconds;

                    perIteration = Math.Max(elapsed / batch, 0.0005);
                    samples.Add(perIteration);
                    iterations += batch;

                    if (options.Yield is not null) await options.Yield();
                }
            }

            samples.Sort();
            return new BenchmarkResult(
                MedianMs: samples[samples.Count / 2],
                MinMs: samples[0],
                FirstRunMs: firstMs,
                Samples: samples.Count,
                Iterations: iterations,
                Description: description,
                ConsoleOutput: output.ToString());
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            throw new UserCodeException(e, output.ToString());
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }
}

/// <summary>An exception thrown by the user's code, with whatever it printed before failing.</summary>
public sealed class UserCodeException(Exception inner, string consoleOutput)
    : Exception(inner.Message, inner)
{
    public string ConsoleOutput { get; } = consoleOutput;

    /// <summary>Exception type, message and the stack frames that belong to user code.</summary>
    public string Format()
    {
        var e = InnerException!;
        var frames = (e.StackTrace ?? "")
            .Split('\n')
            .Select(l => l.TrimEnd())
            .Where(l => l.Length > 0 && !l.Contains(" System.") && !l.Contains(" OptimizationTips.Runtime."));
        return $"{e.GetType().FullName}: {e.Message}\n{string.Join("\n", frames)}".TrimEnd();
    }
}

sealed class InvariantCultureScope : IDisposable
{
    readonly CultureInfo culture = CultureInfo.CurrentCulture;
    readonly CultureInfo uiCulture = CultureInfo.CurrentUICulture;

    // Lessons must print "1234.50", never "1234,50": results are compared across machines.
    public static InvariantCultureScope Enter()
    {
        var scope = new InvariantCultureScope();
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
        return scope;
    }

    public void Dispose()
    {
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = uiCulture;
    }
}

/// <summary>Stops recording after a limit so a print in a hot loop can't exhaust memory.</summary>
public sealed class BoundedStringWriter(int limit) : StringWriter
{
    bool truncated;

    public override void Write(char value)
    {
        if (GetStringBuilder().Length < limit) base.Write(value);
        else truncated = true;
    }

    public override void Write(string? value)
    {
        if (value is null) return;
        var room = limit - GetStringBuilder().Length;
        if (room >= value.Length) base.Write(value);
        else
        {
            if (room > 0) base.Write(value.AsSpan(0, room));
            truncated = true;
        }
    }

    public override void Write(char[] buffer, int index, int count) => Write(new string(buffer, index, count));
    public override void Write(ReadOnlySpan<char> buffer) => Write(new string(buffer));
    public override void WriteLine(ReadOnlySpan<char> buffer) => Write(new string(buffer) + NewLine);
    public override void WriteLine(string? value) => Write(value + NewLine);

    public override string ToString() =>
        truncated ? base.ToString() + $"\n… output truncated after {limit:N0} characters" : base.ToString();
}
