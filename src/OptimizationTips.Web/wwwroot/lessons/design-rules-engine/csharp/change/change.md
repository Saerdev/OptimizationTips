## Change request: `in` and `between`

> **RISK-231:** Writing `Country == "KP" or Country == "IR" or ...` by hand is error-prone, and we keep needing ranges. Please support `in` (a list of values) and `between` (low and high, both included). We've also added a new rule, `night-online-mid-value`, that needs both.

The new harness (`change/harness.cs`) rewrites two rules with `in`, widens `new-account-gift-cards` into `new-account-risky-category` (gift cards, crypto or jewelry), and adds `night-online-mid-value`:

```csharp
Condition.All(W("Hour", "between", new object[] { 1, 4 }),
              W("Channel", "in", new object[] { "Web", "App" }),
              W("Amount", "between", new object[] { 250.0, 600.0 }))
```

For `in`, `Value` is an `object[]` of allowed values. For `between`, it's `object[] { low, high }`. Your code compiles against the new harness as it is, but throws as soon as it meets an `in` rule (the list can't be compared or converted as one value) until you add the operators. Implement them in both designs and check that both give the same decisions.

### In the interpreter (level 1)

One place: `Comparison.IsSatisfiedBy`. Read the field as before, then:

- `in`: `((object[])value).Any(v => Compare(actual, v) == 0)`
- `between`: `Compare(actual, low) >= 0 && Compare(actual, high) <= 0`

About eight lines. `Compare` already knows how to treat numbers, enums (parsed by name) and text, so both operators work on every field type for free, including ones that don't exist yet.

### In the column design (level 3)

More thinking, in more places:

- `in` can't go through `columns.ToNumber(field, value)` (the value is a list now), so it needs its own branch before that line. Each listed value is converted to the column's terms (an enum number, or a text code, or -1 if no transaction in the batch has it) and the result is the `|` of their `EqualMask`s. That's quick, and it reuses the cached masks, but you have to know that the masks exist and that text codes are per batch.
- `between` has two constants, so it doesn't fit `ITest`'s `Test(x, c)` shape. It needs a new kernel, `FillBetween`, with its own bit-packing loop.
- `between` on a text field has no meaning on encoded values, so it must be rejected (`columns.Number` throws).

Around 30 lines across a new branch and a new kernel, and the same bit-layout care as the rest of the file.

### What to notice

| | Interpreter | Column design |
|---|---|---|
| Places touched | 1 method | `Comparison.Evaluate` + a new kernel |
| Works on every field type | automatically | numbers and enums; text only for `in` |
| Risk of a subtle mismatch | low: same `Compare` as `==` | must match level 1 for enums, booleans and missing text values |
| One batch (default size) | ~80-110 ms | ~1.6-2.2 ms |

The optimized design stays about **50× faster** after the change, but every new operator costs a kernel and a careful read of how values are encoded. If the fraud team asks for new operators every week, keep the interpreter as the reference (and for tests and "explain this decision"), and treat the fast engine as a compiler from the same rules, checked against it.
