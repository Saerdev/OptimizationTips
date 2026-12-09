### Measure again: now formatting is the biggest stage

After level 3, formatting is the biggest stage, so now it's the right thing to improve. But `string.Format` is already gone (level 2 removed it), so what is the format stage still spending its time on? Per line:

- `quantity × price × (1 - discount)` and `Math.Round` in **`decimal`**: 96-bit arithmetic done in software, not a single CPU instruction.
- Two `:N2` formats and one `:0` format of a decimal: each one works out digits, rounding and thousands separators from the culture's rules.
- Copying the customer's name and country, padded, for every one of their order lines.

And the parse stage still makes three strings and one `OrderLine` object per row, which the garbage collector has to clean up. Level 4 goes after all of it, one idea at a time.

**Money as whole cents.** `19.99` is parsed as the integer `1999`, and the net amount is integer math:

```csharp
long hundredths = (long)quantity * unitCents * (100 - discountPercent); // 1/100 of a cent
long cents = hundredths / 100;
long rest = hundredths % 100;
if (rest > 50 || (rest == 50 && cents % 2 == 1))
    cents++;
```

The rounding line matters. `Math.Round(decimal, 2)` rounds exactly half a cent to the *even* neighbour ("banker's rounding"), not always up, so the integer version does the same. Otherwise a few lines would be a cent off and finance would notice.

**Numbers written digit by digit.** `AppendMoney` writes `12,345.67` from the right into a small `stackalloc` buffer: two cent digits, the point, then the whole part with a comma every three digits, padded to the column width. No culture lookups, no decimal.

**Customer columns formatted once per customer.** While building the dictionary, each customer's padded name and country (`"Harbor Logistics Ltd          NL  "`) and discount column (`" -  5%"`) become an `Account`. 1,625 customers, formatted once each, instead of 12,883 lines formatting them again. The dictionary is keyed by the number in `CUST-104233`, so the parser doesn't need a string for the code either.

**Order lines that point into the export.** `OrderLine` is now a struct holding `Field(Start, Length)` positions for the invoice, date and SKU instead of copies. The report copies those characters straight from the export text. No strings per row, and a `List` of structs is one array instead of 13,000 separate objects.

**A builder sized for the whole report.** Every line is 111 characters with its newline, so `new StringBuilder(orders.Count * 112)` allocates once. Left to grow on its own, the builder adds a new piece every few thousand characters, and those pieces are still alive whenever a garbage collection runs, so the collector copies them. That sounds minor; in our measurements it was most of the remaining format time.

| | Parse | Format | Whole job (median) |
|---|---|---|---|
| Level 3 | ≈ 1 ms | ≈ 4.5 ms | ≈ 7.5 ms |
| Level 4 | ≈ 0.8 ms | ≈ 0.9 ms | ≈ 2.2 ms |

About **3.4×** on top of level 3, and more than **40×** against the original natively. In the browser the step is bigger still (about 5×), because the WebAssembly interpreter is especially slow at `decimal` math and at allocating.

### What it costs

This is the first level that is clearly *harder to read* than the one before. The money math has to be explained in a comment, the formatting helpers are code someone has to maintain, and the code now assumes things the original didn't: prices have exactly two decimals, discounts are whole percentages, customer codes are `CUST-` and a number. It checks those assumptions and fails the job if they break, which is the honest way to make them. Whether it's worth it depends on the numbers, which is why it comes last.

### The same idea, at two different times

Notice what happened: level 2 and level 4 both "optimize formatting and parsing". Applied first, those rewrites saved a quarter of the job. Applied after the real fix, they made the job more than 3× faster. Neither would have fixed the ticket on its own. The order you do things in comes from the stopwatch, not from which code *looks* slow.

### Where to stop

The job now takes about 2 ms natively for 13,000 lines, and it grows linearly. What's left is spread over finding the commas, a dictionary lookup per line, copying characters into the report and allocating the final text, and none of it dominates. That's a good sign you're done: when no stage stands out any more, further work buys little, and the ticket is closed.
