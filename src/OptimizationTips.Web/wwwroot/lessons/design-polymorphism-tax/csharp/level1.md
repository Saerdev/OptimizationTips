### The original: a LineItem hierarchy and seven calculators

`LineItems.cs` is the model. `LineItem` declares `Amount()`, `IsDiscountable`, `TaxCategory`, `Account` and `CommissionBasisPoints`, and implements the rules every kind shares in terms of them:

```csharp
public virtual long Discount() => IsDiscountable ? Rules.Percent(Amount(), Invoice.DiscountBasisPoints) : 0;
public virtual long NetAmount() => Amount() - Discount();
public virtual long Tax(TaxTable taxes) => Rules.Percent(NetAmount(), taxes.RateFor(Invoice.Region, TaxCategory));
public virtual long Commission() => Rules.Percent(NetAmount(), CommissionBasisPoints);
public virtual long RecognizedNow() => NetAmount();
```

Six sealed subclasses override what differs (`SubscriptionLine` overrides `RecognizedNow()` to spread itself over its months). `Billing.cs` runs seven steps (subtotals, discounts, tax, revenue, commission, recognition, the tax return), each a `foreach` over `List<LineItem>` that calls one method per line. Open/closed, single responsibility, no `switch` on types anywhere: this is how the textbooks say to do it.

### Counting the calls

Follow one line through the run. `AddSubtotals` calls `Amount()`. `ApplyDiscounts` calls `Discount()`, which calls `IsDiscountable` and maybe `Amount()`. `ApplyTax` calls `Tax()`, which calls `NetAmount()`, which calls `Amount()` and `Discount()` (which calls `IsDiscountable` again), plus `TaxCategory`. `AllocateRevenue`, `ComputeCommission` and `RecognizeRevenue` each start that `NetAmount()` chain again, and `FileTaxReturn` calls `Tax()` a second time.

| At 2,000,000 lines (250,000 invoices) | |
|---|---|
| Virtual calls per line | 32–38 |
| `Amount()` computed per line | 6 (12 for discountable kinds) |
| Virtual calls per run | ≈ 70 million |
| Kinds in a row in the list | random: each line is any of 6 |
| Time per run (native .NET) | ≈ 190 ms |

That's about 95 ns per line, for a few dozen additions and multiplications. In the browser, where every call is far more expensive than arithmetic, the same run takes seconds.

### What a virtual call costs

A virtual call is an **indirect jump**: the CPU reads the object's type, looks up the method's address in that type's table, and jumps there. Three things make that expensive here:

1. **It has to be predicted.** Modern CPUs run far ahead of the instruction they're finishing, guessing where each jump goes. For a direct call the target is fixed. For `line.Amount()` it depends on the type of `line`, and in this list the next line is any of six types at random. Most guesses are wrong, and every wrong guess throws away 15–20 cycles of work in flight.
2. **It can't be inlined.** The JIT doesn't know which `Amount()` will run, so it can't paste the three-instruction body into the loop, can't see that `IsDiscountable` is just `true`, and can't skip the discount math for kinds that never have one. Every call is a real call: arguments set up, registers saved, a return.
3. **Nobody remembers the answer.** Each calculator asks the line again. The design keeps every step independent, so the same `Amount()`, `Discount()` and `NetAmount()` are recomputed in five of the seven passes.

The arithmetic is cheap. It's the decision "which method?" made 70 million times, and the same questions asked over and over, that cost.

> **Spot it in code review:** a loop over a `List<BaseClass>` or `List<IInterface>` with mixed implementations, calling several small virtual or interface members per item; base-class "template" methods that call more virtual members inside; several passes over the same items that each call the same virtual methods again.

Press **Run** to see the timing, then move on to level 2.
