## Takeaways

- **A virtual call is a guess and a wall.** The CPU has to predict where an indirect call goes, and with mixed types in random order it guesses wrong most of the time. The JIT can't inline across it, so constants like "this kind is never discounted" can't fold away.
- **Count the calls per item, not per loop.** A base-class rule that calls three virtual members turns one call into four, and seven independent passes that each ask the same questions turn one `Amount()` into twelve.
- **Sealed and exact types let the JIT inline.** In a `List<SealedType>` every call is direct; natively, small methods disappear into the loop. Build the groups when you load the data: sorting objects that were allocated mixed can make things slower.
- **Behaviour that's really data should be data.** Most of what the subclasses "did" was return a constant. A table row per kind, read once per batch, replaces dozens of calls per item.
- **Decide the type once per batch.** One switch per block, then a tight loop that knows its kind, is "polymorphism" with the cost paid once per few hundred thousand items instead of once per item.
- **Fuse the passes.** Computing each line's amount once and recording every total in the same iteration removes most of the remaining work, in any runtime.

### What this design costs you

The hierarchy is the design that's easiest to extend: a new kind of charge is one class, and nothing else changes. Each kind can override any rule, the seven billing steps are independent and owned by different teams, and code that handles a single line (rendering an invoice, an API response, a support tool) works with any of them through `LineItem`. Level 2 already makes the billing code list every kind explicitly. Level 3 removes inheritance altogether: a kind with special behaviour needs a new column in the rules table or a branch in the shared loop, the seven independent calculators become one loop that everyone edits, lines refer to invoices by index, and "all lines of invoice 1234" means searching six blocks.

Keep the hierarchy wherever items are handled one at a time, or a few hundred at a time: request handlers, UI, rules that differ a lot between kinds. It's the hot batch loop over millions of mixed items where the polymorphism tax adds up, and there a table-and-columns representation can live alongside the class model, built for the batch run.

### When *not* to bother

If the items in the loop are mostly one type, or already arrive grouped, the CPU predicts the calls fine and the JIT may devirtualize them for you (dynamic PGO guesses the common type). If each virtual method does real work (a database call, a big calculation), the call overhead is noise. And measure first: a hierarchy with a slow loop is usually slow because of what's *in* the loop, not because of the dispatch.
