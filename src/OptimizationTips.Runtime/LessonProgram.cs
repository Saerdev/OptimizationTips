using System.Reflection;
using System.Runtime.ExceptionServices;

namespace OptimizationTips.Runtime;

/// <summary>
/// Wraps a compiled lesson (harness + one level's solution). The harness contract is a static
/// class named <c>Harness</c> with:
/// <code>
///   public static TInput Setup(int size);              // build input data (not timed)
///   public static TResult Execute(TInput input);       // call the solution (timed); may return Task/Task&lt;T&gt;
///   public static string Describe(TResult result);     // summary used to check every level agrees
///   public const bool MutatesInput = true;             // optional: Setup runs before every timed call
/// </code>
/// </summary>
public sealed class LessonProgram
{
    readonly MethodInfo setup;
    readonly MethodInfo execute;
    readonly MethodInfo describe;

    public bool MutatesInput { get; }

    LessonProgram(MethodInfo setup, MethodInfo execute, MethodInfo describe, bool mutatesInput)
    {
        this.setup = setup;
        this.execute = execute;
        this.describe = describe;
        MutatesInput = mutatesInput;
    }

    public static LessonProgram Load(Assembly assembly)
    {
        var harness = assembly.GetTypes().FirstOrDefault(t => t.Name == "Harness")
            ?? throw new InvalidOperationException("The code has no class named 'Harness'.");

        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
        MethodInfo Find(string name) => harness.GetMethod(name, flags)
            ?? throw new InvalidOperationException($"Harness.{name} was not found.");

        var mutates = harness.GetField("MutatesInput", flags)?.GetValue(null) is true;
        return new LessonProgram(Find("Setup"), Find("Execute"), Find("Describe"), mutates);
    }

    public object? Setup(int size) => Invoke(setup, size);

    public async ValueTask<object?> ExecuteAsync(object? input)
    {
        var value = Invoke(execute, input);
        if (value is not Task task) return value;

        await task.ConfigureAwait(false);
        var type = task.GetType();
        // Task<T> exposes Result; a plain Task (or the internal VoidTaskResult) has nothing useful.
        return type.IsGenericType && type.GetProperty("Result") is { } result
            && result.PropertyType.Name != "VoidTaskResult"
            ? result.GetValue(task)
            : null;
    }

    public string Describe(object? result) => Invoke(describe, result)?.ToString() ?? "(null)";

    static object? Invoke(MethodInfo method, params object?[] args)
    {
        try
        {
            return method.Invoke(null, args);
        }
        catch (TargetInvocationException e) when (e.InnerException is not null)
        {
            ExceptionDispatchInfo.Capture(e.InnerException).Throw();
            throw; // unreachable
        }
    }
}
