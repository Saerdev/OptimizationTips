## The ticket

> **OPS-402:** During Black Friday week the operations dashboard on the warehouse screens lags further and further behind, and order processing slows down with it. By Thursday a refresh takes longer than the gap between refreshes.

The order service is built around a clean domain model. Every change to an order arrives as a **domain event**: an order was placed, shipped or refunded. The `OrderBook` applies each event to its `Order` object, which enforces the rules: you can't ship an order twice, you can't refund more than was paid. There is exactly one source of truth, and derived numbers like an order's total are computed from its lines, never stored twice where they could drift.

The operations dashboard shows one tile per region: orders, revenue, shipped, waiting for shipment, refunded, net revenue. It was written the way the rest of the service is: ask the domain model. Group the orders by region, sum their totals and refunds, count the statuses. It's short, it's correct by construction, and a new tile is one more line.

The warehouse screens refresh it all the time: in this replay, after every 40 events. Each refresh walks **every order placed so far**, every line of every order and every refund. The more orders the week accumulates, the longer each refresh takes, and there are more refreshes every hour. The work grows with the square of the week.

The fix is a structural one: give the dashboard its own model, shaped like the question it asks, and keep it up to date as the events arrive.

### What you'll learn

- Why "query the domain model" makes every read pay for the whole history
- Read models (projections): state that event handlers update so reads don't re-derive it
- The two steps from a per-order read table to running totals per region, and what each costs
- What a projection costs when the product team asks for a new tile (this lesson's change request)
