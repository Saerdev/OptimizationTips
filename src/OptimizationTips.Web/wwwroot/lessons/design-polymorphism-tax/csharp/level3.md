### Rules as a table, lines as columns, one call-free pass per kind

**The structure change:** the class hierarchy is gone. Look at what the subclasses actually differed in: five *constants* (discountable? tax category? account? commission rate? spread over months?) and one *price formula*. Level 3 stores those two things separately.

The constants become a row of data per kind:

```csharp
public readonly record struct KindRules(
    bool Discountable, TaxCategory TaxCategory, RevenueAccount Account, int CommissionBasisPoints, bool SpreadOverMonths);

public static readonly KindRules[] ByKind =
[
    /* Subscription */ new(true,  TaxCategory.Standard, RevenueAccount.Subscriptions, 800, true),
    /* Usage        */ new(false, TaxCategory.Standard, RevenueAccount.Usage,         300, false),
    // ...
];
```

The lines of each kind become a `LineBlock`: plain `int[]` columns (`Invoice`, `Quantity`, `UnitPrice`, `Extra`), with lines referring to invoices by index. The invoices are columns too.

The billing run handles one block at a time, in two tight loops:

```csharp
Price(block, amounts);                       // one switch per kind, then that kind's formula in a loop

bool discountable = rules.Discountable;      // the kind's rules, read once
int commissionRate = rules.CommissionBasisPoints;
for (int i = 0; i < invoiceOf.Length; i++)
{
    int invoice = invoiceOf[i];
    long amount = amounts[i];
    long off = discountable ? (amount * discountRate[invoice] + 5_000) / 10_000 : 0;
    long net = amount - off;
    long lineTax = (net * taxRate[invoice] + 5_000) / 10_000;
    totals[invoice] += net + lineTax;
    // ... discount, tax, net, commission and recognized sums in locals
}
```

### What it removes

The question "which kind is this?" is now answered **once per block** instead of dozens of times per line, and every answer that's the same for the whole block is a local variable. Then all seven steps happen in **one iteration**: the amount is computed once, the discount once, the net once, and subtotal, tax, commission and recognition are recorded together. Revenue per account and tax per category are added once per block, since every line of a kind books to one account and one tax category. Each invoice's tax rate per category is looked up once per invoice, not once per line.

Neither loop calls anything: even `Rules.Percent` is written out. That matters most in the browser, where a call costs several times the arithmetic around it.

| At 2,000,000 lines | Level 1 | Level 2 | Level 3 |
|---|---|---|---|
| Calls per line | 32–38 virtual | 32–38 direct (inlined natively) | none |
| `Amount()` per line | 6–12 | 6–12 | 1 |
| Passes over the lines | 7 | 7 | 2 (price, rules) |
| Objects touched per line | line + its invoice, per step | line + its invoice, per step | none |
| Time per run (native .NET) | ≈ 190 ms | ≈ 53 ms | ≈ 6.2 ms |

About **8.5×** over level 2 and about **31×** over the original natively. In the browser, where level 2 gained little, almost all of the speedup arrives here, because this is the level that removes the calls and the repeated work rather than just making the calls cheaper.

### What it costs

There's no "line" object any more. A kind with genuinely different behaviour can't override a method: it gets a new column in `KindRules` (and a value for every kind), a branch in the shared loop, or its own loop. Adding a kind means a row in the table, a case in `Price`, and a `LineBlock`; the compiler won't tell you if you forget the `Price` case (it falls into the credit formula's `default`), so a test per kind is worth having. Lines know their invoice only by index, and "all lines of invoice 1234" means searching six blocks. The rules loop is also written for this run: a new report means a new sum in it, not a new calculator class.
