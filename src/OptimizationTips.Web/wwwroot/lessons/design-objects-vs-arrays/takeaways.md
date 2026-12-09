## Takeaways

- **Big-O doesn't see memory.** All three levels are O(s·n). The 100× between them is cache misses: a fetch from main memory costs as much as hundreds of multiplications.
- **Objects allocated over time are scattered.** A list sorted by something else visits them in random order, and each `a.B.C` is a chain of misses that can't overlap, because the next address is inside the object you're waiting for.
- **Indexes beat references in hot data.** An `int` into an array is smaller than a reference, can be computed before the data arrives, and keeps related rows in one contiguous block.
- **Keep the hot fields together.** If a loop reads 16 bytes of a 112-byte record, it pays for 112. Columns (struct of arrays) let it pay for 16.
- **Shape the loop to the data.** Once the hot fields are a few numbers, read each one once and do all the work that needs it, instead of one full pass per question.
- **Results depend on the machine.** Cache sizes vary a lot. Layout changes that look small on a workstation can be big on a laptop or a phone, and the WebAssembly runtime adds its own overheads. Measure on what you ship to.

### What this design costs you

The object model is the one everyone can read. `position.Instrument.Currency` says what it means, the compiler checks it, and any method can take a `Position` and get everything about it. Adding a field is one line. The array versions give that up: a position is an index into tables, the relationships are integers the compiler can't check, every new field is a new array to allocate, fill and keep in order, and code that wants "one position" has to gather it from many places. The risk loop in level 3 also bakes in the scenario count and the order of the results.

The object model is the right call for most business code: anything that handles one order, one customer or one request at a time, anything with complex rules per object, and anything where the hot loop isn't over hundreds of thousands of items. A common middle ground keeps the rich objects as the source of truth and builds a compact array snapshot for the one calculation that needs speed, rebuilt when the data changes.

### When *not* to bother

If the loop runs over a few thousand objects, they fit in cache and the layout barely matters. If the time is going to a database call or a network hop, layout is noise. And reach for level 2 before level 3: arrays of structs with indexes get most of the benefit while still reading like records.
