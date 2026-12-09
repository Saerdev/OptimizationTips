### How the reference does it

The reference keeps the same parts with the same responsibilities: a repository, a checkout, a pricing engine, a tax table, a discount service, an event bus with the same four handlers, receipts and a report. What changes is *when* each part does its expensive work: once per day instead of once per order or once per line. It runs in about **12 ms** natively at 5,000 orders, against about **a second** for the starting code (0.8–1.4 s in our runs, depending on how busy the machine was): roughly 80–110×, and it sends **12 queries instead of 19,987**. In the browser, at the default 2,000 orders, the starting code takes about 9–10 s and the reference about 0.4 s.

Here is where the starting code's time goes, measured with timers around each part (natively, 5,000 orders, about 15,000 lines; single runs are noisy, so treat these as sizes, not exact values), in order of impact:

| Part | Time in the starting code | Fix | Concept |
|---|---|---|---|
| Lazy `order.Lines` and `line.Product` | ≈ 290 ms | load the day in a few set-based queries | eager loading, batching |
| `PricingEngine.PercentFor` | ≈ 200 ms | parse the rules once | interpretation overhead |
| `TaxTable.RatePercent` | ≈ 150 ms | parse the table once into a dictionary | reuse expensive setup |
| `LoadCustomer` | ≈ 80 ms | a dictionary instead of `FirstOrDefault` | hash lookup |
| `DailyReport.Build` | ≈ 80 ms | one pass, one `StringBuilder` | deferred execution, group once |
| `DiscountService.Validate` | ≈ 40 ms | no exceptions, memoized per (code, category) | memoization, exceptions |
| Receipts and the digest | ≈ 50 ms | `StringBuilder` | string builders |
| `EventBus.Publish` | ≈ 25 ms | handlers registered per type, called directly | typed dispatch |

**1. Load the day up front (the design problem).** Each order's `Lines` is a query, and the database has no index on `order_lines.order_id`, so each one scans about 78,000 rows. Each line's `Product` is another query: 14,982 of them. The entities were designed so callers "never have to think about" loading, and so nobody did. The reference's repository loads what this use case needs in set-based queries: the day's orders, their lines with one join, the products and the customers with `IN` lists of distinct ids in batches of 1,000 (under the parameter limit). Then it builds the entities with their customer, lines and products already attached: plain data, no repository references. That's 1 scan of `order_lines` instead of 5,000. In an ORM this is `Include(...)` or a split query.

**2. Compile the pricing rules once.** For every line, the starting code split the rule text into 22 rules, then split every rule into conditions and every condition into tokens, then compared strings and parsed numbers: hundreds of small allocations per line. The reference parses the text **once** in the constructor into an array of rules with typed conditions (`Field`, `AtLeast`, the text value, the number) and evaluates them with direct comparisons. The rules are still read from the same text, so the pricing team's workflow doesn't change.

**3. Parse the tax table once.** Same problem, smaller: every line split the 96-line VAT table and each of its lines until it found a match. The reference reads it into a `Dictionary<(string, string), int>` in the constructor (`TryAdd` keeps the first line for a key, exactly like the linear search did).

**4. Customers by key.** `customers.FirstOrDefault(c => c.Id == id)` scanned on average 10,000 rows of the 20,000-customer list per order. Eager loading already fixes this (customers arrive with the orders), and the lookup that remains is a `Dictionary<int, Customer>`.

**5. The report in one pass.** `rows` was a deferred LINQ query, so each of its 90 enumerations (the two `Distinct` lists, then a `Where(...).Sum(...)` or `Count(...)` for every number printed) re-ran `SelectMany` and created a new `ReportRow` for every line: about 1.3 million rows built and thrown away. The reference walks the lines once, accumulating net and tax per category and country (dictionaries) and per hour (arrays), then writes the same text into a `StringBuilder`.

**6. Discount codes without exceptions.** About 3,800 lines had a code that didn't apply, and each threw and caught an exception, after a `new Regex` was built for the format check. A rejected discount code is an everyday outcome, not an exceptional one, so the reference returns `(percent, rejection reason)`. The format `Regex` is a static field, and because the answer for one day only depends on `(code, category)`, each pair is evaluated once and memoized: a few hundred evaluations instead of 5,000. Exceptions are much slower on the WebAssembly runtime, so this fix counts for more in the browser.

**7. Receipts and the digest.** The digest is built with `+=` per order: by the end each append copies about 100,000 characters. The receipts are short, so their `+=` costs less, but they get a reused `StringBuilder` too. The reference appends the same interpolated strings with the same alignment, so the text is identical.

**8. Typed events.** `Publish(object)` called `MakeGenericType`, `GetMethod` and `IsInstanceOfType` for every handler, then `MethodInfo.Invoke` with a new argument array, for about 28,000 events. The reference subscribes handlers per event type (`Subscribe<OrderCompleted>(loyalty)`), keeps a `List<IHandle<T>>` per type, and `Publish<T>` calls `Handle` directly. The delivery count is the same because each handler is registered for exactly the types it implements.

### Things that didn't need fixing

The checkout still allocates a `PricedLine` per line and an event object per publish, and the receipts still use `Money.Format` strings inside interpolations: at 12 ms, the receipts' text formatting is now the biggest part left, and it's work the output genuinely needs. The database's per-query parsing is the harness's, not yours. This is a good place to stop.
