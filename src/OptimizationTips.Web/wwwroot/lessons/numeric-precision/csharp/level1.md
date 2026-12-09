### The original: decimal and LINQ

The code has three steps, each a LINQ pipeline: standardize each column into a new `decimal[]`, compute every customer's risk, then collect the flagged rows. It's short, it reads like the formulas, and it's correct.

At the default size, 35,000 customers × 12 features is **420,000 values**, and each one goes through about a dozen arithmetic operations (two passes for the mean and variance, the subtraction and division to standardize, the multiply-add for the score). That takes about **90 ms**. Level 2 does the same arithmetic in about 1.2 ms.

### decimal is software arithmetic

The CPU has instructions for `float` (32-bit) and `double` (64-bit) floating point: an add or a multiply is one instruction, and the CPU can start one or two every cycle. **There is no hardware for `decimal`.** It's a 16-byte struct (a 96-bit whole number and a scale saying where the decimal point goes), and every `+`, `*` and `/` is a method call that lines up the scales, multiplies 32-bit pieces with carries, and rescales the result. A decimal division is especially expensive.

| Type | Size | Digits | Hardware? | Add | Divide |
|---|---|---|---|---|---|
| `float` | 4 bytes | ~7 | yes | ~1 cycle | a few cycles |
| `double` | 8 bytes | ~16 | yes | ~1 cycle | a few cycles |
| `decimal` | 16 bytes | 28–29 | no | tens of cycles | hundreds of cycles |

On top of that, LINQ calls a **delegate** for every value in every `Select`, `Sum` and `Average`, and `Enumerable.Range(0, features).Sum(...)` runs a whole little LINQ pipeline per customer. And the first `Select(x => (decimal)x)` copies each column into a new array of 16-byte decimals, four times the size of the float column it came from.

### And it buys no accuracy here

`decimal` is exact for numbers that *are* decimal: prices, balances, tax. These features came out of the feature store as `float`, which holds about 7 significant digits. Converting them to `decimal` can't recover digits that were never stored (in fact `(decimal)someFloat` rounds to 7 significant digits). And the two steps that matter most, `Math.Sqrt` and `Math.Exp`, don't exist for `decimal` at all, so the code converts to `double` and back for them anyway.

The model itself was trained in floating point, and its 12 weights are rounded to two digits. Eight more correct digits in the arithmetic don't make a prediction more correct.

> **Spot it in code review:** `decimal` in a numerical loop that isn't about money: statistics, ML features, physics, geometry. Also a cast to `double` and back around `Math` calls, which is a sign the type was chosen for the wrong reason.

Press **Run** to see the timing, then move on to level 2.
