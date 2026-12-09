## Takeaways

- **Graph code is "per visit" code.** The number of visits grows with friends × friends, so a few nanoseconds of overhead per step becomes most of the run.
- **Objects as hash keys cost calls and a trip to the object.** An entity that overrides `Equals` and `GetHashCode` turns every lookup into virtual calls that read the object, and an interface-typed collection adds two more calls per element walked.
- **Ids are better keys than references**: cheap to hash, small, stable and serializable, and a friend list of ids can be a plain array. But a dictionary lookup per step is still a dictionary lookup per step.
- **Handles are ids you can index with.** Number the nodes `0..n-1` when you build the structure, and every per-node fact becomes an array.
- **CSR (offsets + targets) stores all adjacency in one array.** Build it in two passes: count, prefix-sum, fill.
- **A counter array replaces per-query sets and dictionaries.** Allocate it once, let zero mean "not seen", and reset only the entries the query touched.
- **Translate at the boundary.** Real ids in, real ids out; handles never leave the engine.

### What this design costs you

The handle graph is **built once and read many times**. Adding a friendship to a CSR array means shifting everything after it, so it suits graphs that are rebuilt (nightly, or when a batch of changes arrives) rather than edited in place. Live graphs usually keep a small "recent changes" overlay next to the CSR snapshot, or fall back to per-node lists.

Encapsulation is thinner: the graph hands its raw `Offsets`, `Targets` and `Ids` arrays to the query, and nothing stops a caller from writing into them. The object model's read-only collections and id-based equality protected you from that.

Handles also need discipline: they're meaningless outside the graph that issued them, they're easy to mix up (a user handle and a group handle are both `int`; a small `readonly record struct UserHandle(int Value)` prevents that at little or no cost natively), and deleting a node means either leaving a hole or renumbering. Debugging is harder too: a `User` shows its name in the debugger, a handle shows `48213`.

The counter scratch space belongs to one query at a time, and it relies on every query cleaning up after itself: miss one reset and the next query starts with wrong counts. Running queries in parallel means one scratch per thread.

### When *not* to bother

For a graph of a few thousand nodes, or one walked a handful of times per request, the object model is easier to write and easier to change, and the difference is microseconds. Switch to handles when traversals run in bulk (batch jobs, recommendations, routing, dependency resolution over big build graphs) or when the same graph is queried thousands of times.

Related: [The stress test chases pointers through a graph of tiny objects](lessons/design-objects-vs-arrays) applies the same idea to records rather than graphs.
