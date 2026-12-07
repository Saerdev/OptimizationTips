### The original: let it throw, wrap it, log it

This is how a lot of layered code validates input, and every step looks like good practice:

1. `ParseRow` just tries to read the row. If `int.Parse` or `parts[2]` fails, it **wraps** the low-level error in an `InvalidDataException` with a friendlier message, keeping the original as `InnerException`.
2. The import loop catches that, **logs it** ("always log exceptions"), and records the line as rejected.

It's correct, and every kind of bad line is handled:

| Line | What goes wrong |
|---|---|
| `48213,WH-2,N/A` | `int.Parse` throws `FormatException` |
| `48213,WH-2,12.5` | `FormatException` (not a whole number) |
| `48213,WH-2,99999999999` | `OverflowException` (too big for an `int`) |
| `48213,WH-2` | `parts[2]` throws `IndexOutOfRangeException` |

### What a throw costs

`throw` is not a fancy `return`. Each time, the runtime allocates the exception, captures a **stack trace** by walking the call stack, searches up the stack for a matching `catch`, and unwinds the frames in between. That's on the order of **microseconds**, against **nanoseconds** for a successful parse.

Here every bad line pays that twice: once for the original exception and once for the wrapper. Then the logger calls `ex.ToString()`, which turns *both* stack traces into text, resolving method names frame by frame. Real loggers (console, file, Application Insights, Serilog) do the same when you pass them an exception.

At the default size, 20,000 lines with about 6,600 bad ones, that's over 13,000 throws and 6,600 formatted stack traces, and they account for nearly all of the run time even though two thirds of the lines are fine. Nothing here is O(n²); it's a large constant cost paid on every bad line.

### A second smell

Catching `IndexOutOfRangeException` is a warning sign on its own. It normally means a *bug*, and catching it here could hide a real one. Checking `parts.Length` says what you mean.

> **Spot it in code review:** a `try`/`catch` around `Parse`, `Convert.ToInt32`, a dictionary indexer or an array index inside a loop, where the `catch` just records "invalid" and moves on. If failure is an expected, regular outcome, it shouldn't be an exception.

Press **Run** to see the timing, then move on to level 2.
