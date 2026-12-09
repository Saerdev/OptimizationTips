## Takeaways

- **Estimate the memory before production does.** A .NET string costs two bytes per character plus a header, and every object you keep has a header too. "Read it all into objects" typically needs 5–10× the file size, all alive at once.
- **Stream when the answer is small.** If the result is a few totals, read a line (or a chunk), fold it into running totals, and let it go. Memory stops depending on the size of the input.
- **Short-lived garbage is cheap; survivors are expensive.** Level 2 still allocates tens of megabytes, but nothing survives, so the GC barely notices. Level 1's cost came from keeping everything alive.
- **`ReadLine` is the easy 80%.** It handles buffering, line endings and the last line for you. Most streaming code should stop there.
- **Chunks and spans remove the last allocations.** Read bytes into one reused buffer, find lines in place, parse only the fields you need straight from the bytes, and carry the unfinished line over to the next read. A field with only a few possible values (a meter, a status) can be turned into a small number instead of a string.
- **A second pass means a second read.** Streaming gives up random access. Compute everything you need in the same pass, or read the file again; both are usually cheaper than holding it.

### When *not* to bother

If the file is small and stays small (a config file, a few thousand rows), `File.ReadAllLines` and LINQ are the clearest code, and the memory doesn't matter. Level 2 costs nothing in readability and should be the default for any input that grows with the business. Hand-rolled chunked parsing is for formats you control, in jobs a profiler has pointed at; for real CSV with quoting, use a library that streams.
