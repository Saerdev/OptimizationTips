### The original: a rule tree, interpreted per record

`RuleFactory.Build` turns each JSON condition into objects: `AllOf`, `AnyOf`, `Not` and `Comparison`, all behind one `IRule` interface. `RuleEngine.Screen` asks each rule, in order, `IsSatisfiedBy(record)` and stops at the first match. The engine is generic: it takes a `List<T>` and the comparison reads `record.GetType().GetProperty(field)`, so it works for any record type, and new fields need no code.

Every piece is small, testable and easy to read. That's why this is how most rules engines start.

### What one batch does

At the default size, **20,000 transactions × 47 rules**. Most transactions are approved, so they're checked against every rule; most rules fail on their first comparison (a limit rule is `MerchantCategory == X` first, and 11 out of 12 transactions are in another category). That works out to roughly **60 comparisons per transaction, about 1.2 million per batch**, and each one is far more work than the comparison itself:

| Per comparison | What it costs |
|---|---|
| `IsSatisfiedBy` through `IRule` | an interface call per node, for `AllOf` and `Comparison` alike |
| `GetType().GetProperty(field)` | a lookup by name in the type's property cache |
| `property.GetValue(record)` | a reflection call, and the `double`, `int` or enum it returns is **boxed** onto the heap |
| `Enum.Parse(type, "Electronics")` | for enum fields, the rule's value is parsed from text, every time |
| `Convert.ToDouble(...)` twice | interface calls through `IConvertible` to get two numbers to compare |
| `op switch` | a string switch on `"=="`, `">"`, ... |

The actual question, "is 37.5 greater than 600?", is one CPU instruction. Everything around it is the interpreter rediscovering, per record, things that never change during the batch: which property `"Amount"` is, what type it has, what `"Electronics"` means, which operator `">"` is.

Run it: roughly **80-130 ms** for one batch natively (it varies with the machine), so about **100 ns per comparison**. In the browser that's seconds.

### Why it's still a good design

Nothing here is wrong. Rules are data, the engine is generic, and adding an operator is one more case in one method (you'll do exactly that in the change request). Interpreters are the right tool when the rules change more often than they run, or when they run a handful of times. The trouble is only that this one runs 1.2 million comparisons per batch, and the per-node overhead is paid every time.

> **Spot it in code review:** a tree, list or chain of rule/filter/expression objects evaluated per record, with field names as strings, values as `object`, and reflection or a `Dictionary<string, object>` to read fields. The cost is overhead × nodes × records; look for what could be decided once when the rules load.
