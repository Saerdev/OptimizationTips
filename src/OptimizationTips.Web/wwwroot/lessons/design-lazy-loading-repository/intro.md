## The ticket

> **REP-118:** The quarterly "revenue by region and category" export times out for finance. It worked fine in the demo. Please make it finish before the gateway's 30-second limit, and ideally while the CFO is still on the call.

The shop's back office is built on a tidy domain model. An `Order` has a `Customer` and a list of `Lines`; a `Customer` belongs to a `Region`; a line points at a `Product`. A repository turns database rows into those entities and keeps an **identity map**, so each customer exists once per unit of work no matter how many orders reference it. Related entities are **lazy-loaded**: the first time code reads `order.Lines` or `order.Customer`, the entity asks the repository, and the repository queries the database. That's exactly what an ORM's lazy-loading proxies do.

The report was written against that model, and it reads like the question finance asked: take the quarter's orders, walk their lines, group by `order.Customer.Region.Name` and `line.Product.Category`, add up the amounts. No SQL, no joins, nothing to review but business logic.

In the demo database a quarter was 50 orders. In production it's 20,000, and every one of them triggers its own query for its lines, plus a query for every customer and product the report hasn't seen yet. Nobody wrote a loop of queries: it's hidden behind property getters.

The "database" is simulated in the harness: every query pays a fixed round-trip cost of about 10 microseconds of CPU (a real network round trip is 10–100 times longer), then sends its rows back as arrays of boxed values, like a database driver does.

### What you'll learn

- How lazy navigation properties turn a readable LINQ query into thousands of round trips (the N+1 problem in disguise)
- Eager loading: telling the repository what a use case will walk, so it loads each kind of entity with one set-based query
- Why loading full entities is still expensive in a handful of queries: every column, every object, every identity-map entry
- Read queries (the "Q" in CQRS): a query shaped like the report, returning only the columns it needs
