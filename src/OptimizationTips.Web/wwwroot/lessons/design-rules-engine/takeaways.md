## Takeaways

- **An interpreter pays its overhead per node, per record.** Reflection, boxing, parsing the rule's value and switching on the operator happened 1.2 million times a batch, to answer questions whose answers never changed during the batch.
- **Decide once what doesn't change.** Resolving field names, converting constants and choosing operators at load time (level 2) made the batch 16-20× faster with the same rule objects and the same JSON.
- **Compiling to delegates is the 80% answer.** It keeps rules as data, keeps short-circuiting, works one record at a time, and runs everywhere. Most rule engines, validators and query filters should stop here.
- **Batch evaluation turns the loop inside out.** Walking the tree once per batch and evaluating each leaf over a whole column into a bitmask removes per-record dispatch entirely: `And` and `Or` become one instruction per 64 records.
- **Look for questions many rules share.** 36 rules asked `MerchantCategory == X`; caching one mask per `(field, value)` made 72 comparisons cost 15 passes.
- **Measure where the rules overlap and how big the batches are.** Column-wise evaluation wins on big batches of cheap, overlapping conditions, and loses for single records or expensive leaves.

### When *not* to bother

If you evaluate a few hundred records, or the rules change on every call, the interpreter is fine and the easiest to debug: you can print the tree and step through it. If rules run in a database, translate them to a `WHERE` clause and let the database do level 3 for you. And if the rule set is small and stable, plain C# code reviewed and deployed like any other is faster than any engine and clearer than JSON.

### What this design costs you

- **Generality.** Level 1 screens any record type and reads any property by name. Levels 2 and 3 know `Transaction`'s fields in a hand-written table; a new field is a code change (or a source generator).
- **Extensibility.** A new operator is one `case` in the interpreter. In level 2 it's a set of lambdas, in level 3 a kernel per operator and a decision about what it means for encoded text. The change request makes you feel this.
- **Semantics to keep in sync.** Three places now define what `==` means (`Compare`, the compiled lambdas, the kernels). They must agree exactly, including enums, booleans and values missing from the batch, or decisions change silently.
- **Debuggability.** "Why was this transaction declined?" is easy to answer by walking the interpreter. With bitmasks you need a separate explain path that evaluates one record.
- **Shape.** Level 3 only makes sense for batches. A synchronous, one-transaction-at-a-time API should use level 2.
