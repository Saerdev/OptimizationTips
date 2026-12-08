### Read every character once, as a number

`csv.charCodeAt(p)` returns the character at position `p` as a plain number (`'0'` is 48, `'A'` is 65, `','` is 44) without creating a string. With that, the whole import becomes one pass over the text with a position `p` that only moves forward.

**The amount goes straight into cents.** Our amounts are always digits, a dot and exactly two digits (the setup promises it), so that's a whole number of cents with a dot in it:

```js
// "1234.50": 1, 12, 123, 1234 ... then 1234 × 100 + 5 × 10 + 0 = 123450
amount = amount * 10 + digit;
```

No `parseFloat`, no multiply-by-100 and round: the integer is exact from the start.

**A currency code is a number in disguise.** It's always three letters A–Z, so there are only 26 × 26 × 26 = **17,576** possible codes. Read the letters as a base-26 number and every code gets its own slot in a typed array:

```js
// "EUR": E = 4, U = 20, R = 17  ->  (4 × 26 + 20) × 26 + 17 = 3,241
const currency = (c0 * 26 + c1) * 26 + c2;
cents[currency] += amount;
```

No string, no hashing. `cents` is a `Float64Array`, which holds whole numbers exactly up to 2^53, far beyond any day's payments.

**The status check finds the next line for free.** Almost every row ends in `settled\n`. If the next 8 characters are exactly that, add the amount, and the next line starts right after them. Otherwise, jump to the next `\n` with `indexOf`.

| | Per row |
|---|---|
| Level 1 | ~16 allocations, `parseFloat`, objects, `groupBy` |
| Level 2 | 5 `indexOf` calls, 1–2 short strings, `parseFloat`, a `Map` lookup |
| Level 3 | one `charCodeAt` read per character, one typed-array write, **no allocations** |

Same totals as level 1, a small fraction of the time. Press **Benchmark** to compare all three.

### Hand-rolled means you own the validation

`parseFloat` is very forgiving: `parseFloat("12abc")` is `12`, and `parseFloat("")` is `NaN`, which then quietly poisons a total. This level is deliberately **stricter**: it throws, with the offending row, on `10.5`, `10.055`, `.05`, a lowercase or two-letter currency, a missing field, or more than 12 digits. Note the checks are written as `!(c >= 0 && c <= 25)`: reading past the end of the string gives `NaN`, and `NaN` fails every comparison, so this form rejects it too.

That strictness is fine **because the format is ours to define**: the export is machine-generated and agreed with the provider. If the file comes from people, might contain negative amounts, quoted fields or `\r\n` line endings, keep the library calls (level 2), or use a real CSV parser such as **Papa Parse**.
