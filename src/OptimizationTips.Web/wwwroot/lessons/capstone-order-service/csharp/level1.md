### A tour of the order service

The harness owns the **database** (read its comment for what a query costs), the row types it returns, and the `DayResult` the service must produce. Everything else is in the solution file, in this order:

**`OrderService.ProcessDay`** is the composition root and the main loop. It builds the parts (repository, pricing engine, tax table, discount service, event bus and its four handlers), then for each of the day's orders it prices the order, builds its receipt, publishes `ReceiptIssued`, and appends a line to the accounting digest. At the end it sums the totals and builds the daily report.

**The domain model and the repository.** `Customer` and `Product` are plain classes. `Order` and `OrderLine` are entities that load related data the first time you touch it: `order.Customer`, `order.Lines` and `line.Product` each call back into the `OrderRepository`, which asks the database. The repository keeps the customer list in memory after loading it once.

**`Checkout.Price`** prices one order, line by line:

1. gross = catalogue price × quantity;
2. the **pricing rules** give a percentage (every matching rule adds its percentage, capped at 15) for the line's category and quantity and the customer's tier and country;
3. if the order has a **discount code**, the `DiscountService` validates it for this line's category and returns its percentage, which applies to what's left after the rule discount; if the code doesn't apply, it throws a `DiscountException` saying why, and the checkout publishes `DiscountRejected`;
4. **VAT** comes from the `TaxTable` for the customer's country and the product's category, rounded to the cent;
5. it publishes `LinePriced`, and after the last line, `OrderCompleted`.

**`PricingEngine`** and **`TaxTable`** read their configuration as the business maintains it, as text from the `settings` table: rules like `when category = toys and quantity >= 4 then percent 5`, and VAT lines like `DE books 6`.

**`DiscountService`** checks the code's format with a regular expression, finds it among the codes loaded from the database, and checks its dates and category.

**`Receipts.Build`** writes the receipt text: a header, one aligned line per order line with the gross amount and the discount, and the totals. `Money.Format` turns cents into `123.45`.

**`EventBus`** keeps a list of handler objects. `Publish` works out which handlers implement `IHandle<T>` for the event's type and calls their `Handle` method. The handlers are small: loyalty points per euro (doubled for gold customers), a count of rejected codes per code, a running total per category for the dashboard, and a count of receipt characters for the audit trail.

**`DailyReport.Build`** turns the processed orders into report rows with LINQ and prints net and tax per category and per country, and net and line counts per hour of the day.

### What has to stay the same

- Every number in `DayResult`, and every receipt, the digest and the report, character for character.
- `EventsHandled` counts every delivery of an event to a handler, so every event must still reach every handler that handles its type.
- `RejectedCodeLines` counts order lines, not orders: a code is checked once per line, against that line's category.

Press **Run** to see the timing and the number of queries, then start measuring.
