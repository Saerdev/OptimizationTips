### Measure, then fix the hot spot: a Dictionary

The stopwatch said almost three quarters of the time is in **Match**, so that's where the work goes. The question each order line asks is "which customer has this code?", and a list can only answer it by searching. A `Dictionary` answers it by **looking up**: it hashes the code and jumps straight to the right entry.

```csharp
var customersByCode = new Dictionary<string, Customer>(input.Customers.Count);
foreach (var customer in input.Customers)
    customersByCode[customer.Code] = customer;

// for every order line:
if (!customersByCode.TryGetValue(order.CustomerCode, out Customer customer)) { ... }
```

Building the dictionary is one pass over the 1,625 customers. After that, each of the 13,000 lookups costs about the same no matter how many customers there are.

| | At 13,000 lines |
|---|---|
| Level 2: comparisons in `Find` | ≈ 10.7 million |
| Level 3: dictionary inserts + lookups | 1,625 + 13,000 |
| Match stage | ≈ 72 ms → ≈ 0.3 ms |
| **Whole job (median)** | **≈ 73 ms → ≈ 7.5 ms** |

That's **10×** on top of level 2 and about **13×** against the original natively, from five lines of code. (In the browser the step is closer to 5×: the interpreter is relatively slower at the `decimal` formatting that's left, so that part weighs more there.) Matching is now **O(o + c)** instead of **O(o × c)**: it grows in a straight line.

Try the size picker again. Level 1 grew 3–5× from one size to the next; this level about doubles (≈ 3.5 ms, 7.5 ms, 17 ms natively for 6,500, 13,000 and 26,000 lines). Linear growth is what you want from a nightly job: next year's data costs about what this year's costs, times the growth of the business, not times its square.

### Now measure again

Look at the console output. The stages now read roughly:

| Stage | Level 3 |
|---|---|
| Parse | ≈ 1 ms |
| Match | ≈ 0.3 ms |
| Format | ≈ 4–5 ms |

The hot spot has **moved**. Formatting was 7% of the original job, too small to be worth anyone's afternoon. Now it's most of what's left. Every fix changes the profile, so the stopwatch is not a one-time thing: measure, fix the biggest stage, measure again.

(The numbers jump around a little from run to run. A garbage collection pauses whatever stage happens to be running, which is one more reason to look at several runs, and at the median, before drawing conclusions.)
