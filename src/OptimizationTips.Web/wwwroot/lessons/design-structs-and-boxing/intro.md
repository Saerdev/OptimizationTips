## The ticket

> **OBS-219:** The service-mesh dashboard's per-minute call summary is falling behind at peak traffic: one minute of call logs takes longer than a minute to summarize when we're busy, and it's worst in the browser-based ops console. The aggregator was written to be allocation-free (it's all structs!) but the profiler says it lives in `ValueType.Equals`.

Every minute the mesh sidecars hand over the minute's service-to-service call logs, and the aggregator turns them into dashboard rows: for each caller, callee and status class (2xx, 4xx, 5xx), the number of calls, mean latency, p95 and max.

Whoever wrote it knew that allocating an object per call is wasteful, so every small type is a `struct`: the series key, the latency sample, the measurement. The status class is a one-byte `enum`, because that's all it needs. There's even an `IMeasurement` interface so that queue waits and database queries can be recorded the same way later. It reads well and it was reviewed.

But a struct only stays a struct as long as you treat it like one. Pass it as an interface, compare it through `object`, or use it as a dictionary key without telling .NET how to compare it, and the runtime quietly copies it into a heap object and falls back to slow, general-purpose code, sometimes dozens of times per call.

### What you'll learn

- What boxing is, and the everyday code that causes it
- Why a struct dictionary key needs `IEquatable<T>` and a real `GetHashCode`, and how badly the defaults can collide
- Why `IComparable` (non-generic) is slow for structs and `IComparable<T>` isn't
- Generic methods with `where T : struct, IInterface`: interface-based design without the boxing
- When a key made of small ids can stop being a key and become an array index
