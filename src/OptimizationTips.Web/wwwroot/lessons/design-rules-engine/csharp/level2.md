### Compile the tree once into typed delegates

The rule objects stay, and so does the JSON. What changes is *when* the tree does its thinking. `IRule` loses `IsSatisfiedBy` and gains `Compile()`, which runs **once per batch** (in a real service, once per rule-set version) and returns a `Func<Transaction, bool>`:

- `Comparison.Compile()` looks the field up in `TransactionFields`, a hand-written table from field name to a typed accessor like `t => t.Amount`. The rule's value is converted once: `"Electronics"` becomes `4.0`, `true` becomes `1.0`. The operator is chosen once, by returning a different lambda for each: `t => number(t) > c`.
- `AllOf`, `AnyOf` and `Not` compile their children and return a lambda that combines them, with the same short-circuiting. Two-child nodes get a special case (`a(t) && b(t)`) because they're the common shape.

The tree is still there; it's just a **compiler** now. What runs per record is a small graph of delegates that each do one typed thing.

| Per comparison | Level 1 | Level 2 |
|---|---|---|
| find the field | `GetProperty("Amount")` | done at compile time |
| read the value | reflection + boxing | a delegate call returning `double` |
| the rule's value | `Enum.Parse` / `Convert.ToDouble` | a captured `double` |
| the operator | string switch | chosen at compile time |

### The structure change

The engine is no longer generic over `T`: `Screen` takes a `List<Transaction>`, and `TransactionFields` is the one place that knows its fields. Adding a field to `Transaction` now means adding a line there (or generating that table with a source generator). That's the price of not discovering fields at runtime.

### Result

About **5-6.5 ms**, **16-20× faster**, with identical decisions. That's roughly 250-330 ns per transaction, or ~5 ns per comparison: two or three delegate calls each.

This is the step most real systems take, and it's where you'd usually stop. `System.Linq.Expressions` can go one step further and generate real IL for the whole tree, but on WebAssembly (and on iOS, and with Native AOT) expression trees fall back to an interpreter, so we stay with delegates.

### What's still slow

Each transaction still makes ~60 delegate calls, one per tree node it visits, and each is an indirect call the CPU can't inline or predict well, because the same call site jumps to a different lambda for every rule. And 36 of the rules start with the same kind of question, `MerchantCategory == X`, which gets asked 36 times per transaction.
