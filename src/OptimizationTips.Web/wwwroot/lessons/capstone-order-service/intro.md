## The ticket

> **OPS-2024:** On Black Friday the end-of-day close (pricing, receipts, the accounting digest and the sales report) ran so long that the receipts went out the next morning and finance closed the books a day late. Next year will be bigger. The close has to keep up with the busiest day we can imagine.

Every evening the order service closes the day. It loads the day's orders, prices every line (catalogue price, the pricing team's rules, the customer's discount code, VAT for their country), writes a receipt per order, publishes domain events that the loyalty program, the fraud monitor, the live sales dashboard and the audit trail listen to, and finally builds a one-line-per-order digest for accounting and a sales report for management.

The service was built by a careful team. It has a repository with entities that load their related data on demand, a pricing engine that reads the rules exactly as the pricing team writes them, discount codes that explain why they were rejected, and an event bus that lets anyone add a handler without touching the checkout. Each part is small, tested and easy to read. On a normal day of a few hundred orders, the close takes a blink.

Black Friday was 5,000 orders. Nothing crashed, nothing was wrong; it was just slow, everywhere at once.

### Your goal

Make `OrderService.ProcessDay` at least **25× faster** at the default size (2,000 orders, a busy weekday; Black Friday's 5,000 is the largest size) while producing **exactly the same result**: the same totals, the same receipts character for character, the same digest, the same report, the same number of event deliveries and loyalty points. The benchmark compares your result with the starting code, so you'll know immediately if a change altered the output.

This is a whole service, not one loop. There are bottlenecks of very different kinds and sizes: how data is loaded, how rules are evaluated, how failures are reported, how text is built, how events are dispatched, how the report is computed. One of them is in the *design* of a layer, not in a single line. Measure first (the console shows the query count), fix the biggest, and measure again. You can change anything in the solution file, including the classes, as long as the harness's calls still compile.

### What you can use

- [Two database queries for every order in the report](lessons/n-plus-one-queries): N+1 queries, batching and set-based loading
- [A quarterly report sends one query per order](lessons/design-lazy-loading-repository): lazy navigation properties and eager loading
- [Every transaction walks a tree of rule objects through reflection](lessons/design-rules-engine): compiling rules once instead of interpreting them per record
- [Asking the rate engine the same question for every cart line](lessons/memoize-pure-calls): remembering the answers to pure calls
- [Parsing log lines with a new Regex every time](lessons/regex-log-parsing): building expensive objects once
- [Using exceptions to detect bad input](lessons/exceptions-control-flow): `try`/`catch` as an `if`
- [Every event is boxed, matched against every subscriber and invoked by reflection](lessons/design-event-bus): typed dispatch
- [Searching a list inside a loop](lessons/lookup-in-loops), [Re-running a LINQ query by accident](lessons/linq-reenumeration) and [Building a big string with +=](lessons/string-building): the Foundations habits, still useful
