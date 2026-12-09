## Takeaways

- **A struct is only cheap while it's treated as a struct.** Converting it to `object` or an interface boxes it: a heap allocation and a copy, invisible in the code.
- **Struct keys need `IEquatable<T>` and `GetHashCode`.** Without them every lookup boxes, `Equals` may compare fields one by one through reflection, and the fallback hash can be terrible: here native .NET hashed only the caller and the browser runtime XORed the fields, so each key shared its hash code with 25 to 50 others. `HashCode.Combine` over all the fields is the one-line fix (or declare a `record struct`, which writes both for you).
- **Prefer the generic interfaces.** `IComparable<T>`, `IEquatable<T>` and `IComparer<T>` let collections and sorts work with structs directly. The non-generic versions box on every call.
- **Constrain instead of accepting an interface.** `void Record<T>(in T m) where T : struct, IMeasurement` keeps the interface as the contract and compiles a specialized, unboxed copy per struct.
- **A key made of small, dense ids can be an index.** When every part of the key has a small known range, `(caller · 64 + callee) · 6 + class` replaces hashing, buckets and `Equals` with a multiply and an add, and flat arrays replace a heap object per row.
- **Compute only what you report.** The dashboard shows one percentile, so the final design selects it instead of sorting every row.

### What this design costs you

Level 2 costs almost nothing: an `Equals`, a `GetHashCode` and a generic signature. It's the version to write by default. What you give up with structs in general is reference semantics: every assignment copies, mutating a copy doesn't change the original, and large structs can cost more to copy than a class costs to allocate.

Level 3 gives up real flexibility. The table has a slot for every *possible* key (64 × 64 × 6 = 24,576), so it only works because service ids are small and dense. If ids become GUIDs or names, the registry grows to 10,000 services, or someone adds a region to the key, the table explodes and you need the dictionary back (or a step that maps each id to a small number first). The aggregation is also harder to read: per-slot arrays, a counting sort and a quickselect instead of "a list of samples per series", and quickselect leaves the samples only partly ordered, so a feature that wants p50 and p99 as well has to select three times or sort after all. Keep the level 2 design unless the volume is high and the key really is a few small ids.

### When *not* to bother

A few hundred boxes per request in ordinary application code won't show up anywhere; the runtime allocates them very cheaply. Boxing matters in loops that run per item over large inputs, and in libraries other people call in their hot paths. Fix a struct key without `IEquatable<T>` wherever you see it, though: how badly its default hash collides depends on the field layout and on the runtime, so it can be fine in your tests and slow in production.
