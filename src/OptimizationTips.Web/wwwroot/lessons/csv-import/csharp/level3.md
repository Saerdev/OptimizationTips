### Parse exactly the format we have

`decimal.Parse` has to handle everything a number can look like: signs, whitespace, thousands separators, exponents, 28 significant digits, and the rules of whichever culture you pass in. Our amounts are much simpler, and the setup promises it: **digits, a dot, exactly two digits**. That's a whole number of cents with a dot in it, so we read it as one:

```csharp
// "1234.50" -> 1234 -> then × 100 + 5 × 10 + 0 = 123450
whole = whole * 10 + digit;              // for each digit before the dot
return whole * 100 + tens * 10 + ones;   // the two digits after it
```

A `long` holds up to about 92 quadrillion cents, and integer addition is exact, so the totals are identical to level 1's `decimal` sums. This is the other correct way to handle money: **integer minor units** (cents, pence, öre). Many payment APIs send amounts this way for exactly this reason.

### A currency code is a number in disguise

The dictionary is there to map `"EUR"` to its running total. But a currency code is always three letters A–Z, so there are only 26 × 26 × 26 = **17,576** possible codes. Read the letters as a base-26 number and every code gets its own slot in a plain array:

```csharp
// "EUR": E = 4, U = 20, R = 17  ->  (4 × 26 + 20) × 26 + 17 = 3,241
int slot = (c0 * 26 + c1) * 26 + c2;
cents[slot] += amount;
```

No hashing, no string comparison: one multiply-add and an array write. Two arrays of 17,576 entries take about 200 KB, and only 8 slots are ever used, so at the end we loop over them once and turn the used slots back into strings.

| | Per row |
|---|---|
| Level 2 | `decimal.Parse` (general-purpose, culture-aware), hash the currency, `decimal` addition |
| Level 3 | a handful of digit checks and multiply-adds, one array write, `long` addition |

### Hand-rolled means you own the validation

Every check `decimal.Parse` used to do for us is now our job, and skipping them is how hand-rolled parsers turn bad data into wrong numbers instead of errors. So this level is deliberately strict, and **throws** with the offending row on anything unexpected:

- `10.5`, `10.055` and `.05` are rejected. (Levels 1 and 2 accept all three; `10.055` is quietly cut down to `10.05` at the very end, when the total is converted to cents.)
- `eur` or `EU` is rejected, where level 1 would have created a separate `eur` total.
- No signs, no spaces, no thousands separators, no more than 12 digits before the dot (so the `long` can't overflow).

That's fine **because the format is ours to define**: the export is machine-generated and the format is agreed with the provider. If the file came from people (a spreadsheet someone saved), or the provider might add negative amounts for refunds, the library parser is the safer choice.
