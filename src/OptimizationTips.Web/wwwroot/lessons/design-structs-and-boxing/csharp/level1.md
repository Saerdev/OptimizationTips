### The original: struct keys with default equality, passed around as interfaces

`Types.cs` has four small types. `CallKey` (caller id, callee id, status class) names a series. `Latency` wraps the microseconds and implements `IComparable` so samples can be sorted. `IMeasurement` is the extension point, and `CallMeasurement` is a struct implementing it. `Aggregator.cs` records each measurement into a `Dictionary<CallKey, Series>` and, at the end, sorts each series to read off the p95.

All the types are structs, and none of it allocates per call. On paper.

### Boxing

A struct lives inline: in a local variable, in an array, inside another object. `object` and interfaces, though, are references: they have to point at something on the heap. So when a struct is used *as* an `object` or an interface, .NET **boxes** it: allocates a small heap object and copies the struct into it. It happens silently, and here it happens in three places.

**1. `Record(IMeasurement measurement)`.** Passing a `CallMeasurement` as `IMeasurement` boxes it. One allocation per call, and `measurement.Key` is now an interface call on the heap copy.

**2. `CallKey` as a dictionary key.** The dictionary needs `GetHashCode` and `Equals`. `CallKey` doesn't define them, so it inherits `ValueType`'s general-purpose versions, which have to work for *any* struct:

- Every call takes the key as `object`, so each `GetHashCode` and each `Equals` boxes (`Equals` boxes both keys).
- The fallback **hash is weak**, in a way that depends on the runtime. Two ints and a one-byte enum make 9 bytes, padded to 12, and native .NET won't hash or compare padding bytes: it falls back to hashing **only the first field**, the caller, and to comparing the fields one by one through reflection. The browser's runtime (.NET on WebAssembly) hashes all the fields but combines them with XOR, and service ids are below 64, so every key lands on one of just **64 hash codes**.

Either way, keys pile up on the same hash code, and the dictionary has to call that boxed `Equals` on each of them until it finds the right one. The busiest keys were inserted first, so they sit at the far end of their chains.

**3. Sorting through `IComparable`.** `List<Latency>.Sort()` finds that `Latency` only implements the non-generic `IComparable`, so it compares through `object`: every comparison boxes both samples and calls `CompareTo(object)`, which unboxes one again.

| At 200,000 calls, 3,285 series | |
|---|---|
| Measurements boxed by `Record` | 200,000 |
| Other keys sharing a call's hash code (traffic-weighted) | ≈ 25 native (same caller), ≈ 50 in the browser (same XOR) |
| Boxed `Equals` per lookup | dozens |
| Comparisons while sorting, each boxing 2 samples | ≈ 1.7 million |
| Time per run (native) | ≈ 315 ms |

That's about 1.6 µs per call natively, nearly all of it walking hash chains with a boxed, field-by-field `Equals`. In the browser the chains are twice as long and every call and allocation costs more.

### Why nobody noticed

Nothing here is a warning or an error, and every piece works. In a test environment with five services, the chains are short and the run is fast. The collisions only appear with production's service count and traffic shape, and the boxing shows up as garbage-collector activity and time inside `ValueType.Equals`, not as a hot line in this code.

> **Spot it in code review:** a struct used as a `Dictionary` or `HashSet` key without `IEquatable<T>` and `GetHashCode`; a struct implementing non-generic `IComparable`; a struct passed to a parameter typed as an interface or `object`; `List<IInterface>` holding structs.

Press **Run** to see the timing, then move on to level 2.
