## Takeaways

- **Real slow code has several problems at once.** None of them is dramatic on its own, and each section looks fine in review. Together they turned a 4 ms job into 600 ms.
- **Fix the biggest first, then measure again.** Half the time was one innocent-looking `Count(...)` per agent. The exceptions, which feel like the "obvious" problem, were one of the smallest natively.
- **A query variable is a recipe, not a result.** `var active = tickets.Where(...)` runs again every time you count or loop over it. If you'll read it more than once, `ToList()` it, or better, compute what you need in one pass.
- **One pass can replace many.** Filtering, counting per key and collecting lists can all happen in the same loop over the input, with arrays or dictionaries as accumulators.
- **Don't add what you'll remove.** Skipping spam on the way in is simpler and faster than removing it afterwards.
- **The browser changes the weights.** Exceptions and allocations cost relatively more on the WebAssembly runtime than natively. The ratios between fixes shift; the fixes don't.

### When *not* to bother

A digest for a three-person team with a few hundred tickets runs in a blink, slow habits and all. And a single pass that does six things is harder to change than six small sections; if the job has room to spare, `ToList()` on the two queries and a `StringBuilder` already get you most of the way while keeping the sections apart.
