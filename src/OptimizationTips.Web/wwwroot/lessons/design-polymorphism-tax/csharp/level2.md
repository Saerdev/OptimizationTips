### One sealed list per kind of line

**The structure change:** the class hierarchy stays exactly as it was; the **ledger** changes. Instead of one `List<LineItem>` in invoice order, it keeps one list per kind: `List<SubscriptionLine>`, `List<UsageLine>`, and so on, each filled in one go. Each billing step now runs six short loops, one per list:

```csharp
foreach (var line in l.Subscriptions) line.Invoice.Tax += line.Tax(taxes);
foreach (var line in l.Usage)         line.Invoice.Tax += line.Tax(taxes);
// ...
```

The rules are untouched: `Tax()`, `Discount()`, `NetAmount()`, `Commission()` are still the base-class methods from level 1.

### Why it's faster

**Every call site sees one exact type.** The subclasses are `sealed`, so in a `List<SubscriptionLine>` an element can't be anything else. A call like `line.Tax(taxes)` no longer has to look anything up: it's a direct call to a known method, and native .NET goes further and inlines it. Inside, `IsDiscountable` becomes the constant `true`, `CommissionBasisPoints` becomes `800`, and `Amount()` becomes `seats * pricePerSeat * months`. For `HardwareLine` the discount code disappears entirely. And since the target is fixed, there's nothing for the CPU to mispredict.

**The objects sit together.** Each list is filled in one go, so a kind's objects are allocated next to each other and each loop walks memory in order. That matters: simply *sorting* level 1's single list by kind made it slower (≈ 270 ms instead of ≈ 190 ms), because its objects were allocated in invoice order and a by-kind walk jumps all over the heap. Grouping has to be part of how the data is built, not a step bolted on.

| At 2,000,000 lines | Level 1 | Level 2 |
|---|---|---|
| Kinds per loop | 6, mixed | 1 |
| Virtual calls | ≈ 70 million | none (direct) |
| `Amount()` per line | 6–12 | 6–12 (now inlined) |
| Time per run (native .NET) | ≈ 190 ms | ≈ 53 ms |

About **3.6×** natively, and every `LineItem` method still works for code that handles one line at a time (`AllLines()` gives the old view, grouped by kind).

In the browser the gain is smaller. Its WebAssembly interpreter doesn't inline these methods or speculate past jumps the way a native CPU does, so a direct call is cheaper than a virtual one but still a call. The work is all still there.

### What's still slow

The work itself hasn't changed. Each line is still a heap object with a reference to its `Invoice` object, and each of the seven steps follows that reference and recomputes what the previous step already knew: `Amount()` up to twelve times per line, `NetAmount()` five times, `Tax()` twice. Seven passes over two million objects.

### What it costs

The billing code now names every kind of line. Adding a seventh kind means adding a list to the ledger and a loop to each of the seven steps; forget one and that kind is silently skipped by that step. A test that checks every `LineKind` has a list and appears in every step is cheap insurance.
