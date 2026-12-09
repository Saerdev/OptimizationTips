### `IEquatable<T>`, `IComparable<T>` and a generic constraint: nothing is boxed

**The structure change:** the types and the interface stay; every place a struct meets `object` or an interface becomes generic and strongly typed. Three edits.

**1. `CallKey` says how to compare and hash itself:**

```csharp
public readonly struct CallKey : IEquatable<CallKey>
{
    public bool Equals(CallKey other) =>
        Caller == other.Caller && Callee == other.Callee && StatusClass == other.StatusClass;

    public override bool Equals(object obj) => obj is CallKey other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Caller, Callee, StatusClass);
}
```

`HashCode.Combine` mixes all three fields properly, so the 3,285 keys spread over the buckets instead of sharing 64 (or one per caller) hash codes. `Dictionary<TKey, TValue>` uses `EqualityComparer<TKey>.Default`, and for a type that implements `IEquatable<TKey>` that comparer calls `Equals(CallKey)` directly: no boxing, no reflection, three `int` compares the JIT can inline. A lookup now compares against about one key, not dozens. Keep the `Equals(object)` override consistent with the typed one, and remember the rule: equal keys must have equal hash codes. (A `record struct` would generate all of this for you.)

**2. `Latency : IComparable<Latency>`:**

```csharp
public int CompareTo(Latency other) => Micros.CompareTo(other.Micros);
```

`List<T>.Sort()` checks whether `T` implements `IComparable<T>`. If it does, it uses a sort specialized for `T` that calls `CompareTo(T)` directly: two `int`s compared, no allocation.

**3. `Record<T>(in T measurement) where T : struct, IMeasurement`:**

The call site doesn't change: `aggregator.Record(new CallMeasurement(log))` infers `T`. Because `T` is a struct, .NET compiles a **separate copy of `Record` for `CallMeasurement`**, in which `measurement.Key` is a plain field read, not an interface call on a boxed copy, and `in` passes the struct by reference. `IMeasurement` is still the contract: when queue waits arrive as `QueueMeasurement`, they get their own compiled copy, still unboxed.

| At 200,000 calls | Level 1 | Level 2 |
|---|---|---|
| Boxed `Equals` per lookup | dozens | 0 (≈ 1 typed, inlined) |
| Boxes per run | millions | 0 |
| Time per run (native) | ≈ 315 ms | ≈ 9.5 ms |

About **33×**, with the same types, the same dictionary and the same interface.

### What's left

Now the cost is the work itself. Each call still hashes its key and probes the dictionary, appends to a `List<Latency>` inside a `Series` object, and at the end every series is **fully sorted** (about 1.7 million comparisons) just to read one element out of it. Look at the key again: two ids below 64 and a status class below 6. That's not really something that needs hashing at all.
