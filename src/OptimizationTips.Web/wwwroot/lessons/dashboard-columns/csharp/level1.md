### The original: one LINQ query per tile

Each tile builds its query from its filters, the same way a search screen does: start with all orders, add a `Where` for the region if the tile has one, another for the status, and one for the date range. Then `Sum(o => o.Amount)` for a total, or `GroupBy` month and `Sum` each group for the bar charts. It reads like the tile's description, it's easy to add a new tile, and every number is right.

### What one page load does

Every tile scans the **whole** list. At the default size that's:

324 tiles × 100,000 orders = **32.4 million** visits to an `Order`

That's **O(t·n)**: *t* tiles times *n* orders. Each visit is more work than it looks:

- The `Where` iterator calls up to three **delegates**, and each lambda reads `tile.Region`, `tile.Status`, `tile.From` and `tile.To` through the captured `tile` object.
- The filters run in the order they were added, so most tiles compare **strings** (`o.Region == tile.Region`) and a nullable enum before they get to the date range, which is the test that rejects the most orders. Two out of three orders are older than any tile looks.
- Every match adds a **`decimal`**, and each of the 54 monthly tiles builds a `GroupBy`: a hash table of month numbers, each with a growing list of matching orders.

### Why a visit to an object is expensive: cache lines

The CPU never reads memory one value at a time. It fetches **cache lines** of 64 bytes, and only data already in its caches is fast to read; a trip to main memory costs as much as a few hundred simple instructions.

A `List<Order>` doesn't contain the orders. It holds **references** (8-byte addresses), and each `Order` lives somewhere else on the heap. Following those addresses is called **pointer chasing**. This cache was filled channel by channel and then sorted by `Id`, so the next order in the list is usually nowhere near the previous one in memory.

Each `Order` is about 128 bytes (two cache lines), plus its own `OrderNumber` string. The dashboard needs `Region`, `Status`, `CreatedAt` and `Amount`: 36 bytes. The rest (names, tax, shipping, item count) gets dragged into the cache anyway, because it shares those lines. 100,000 orders spread over about 18 MB of heap, and every page load pulls them through the cache **324 times**.

### And `decimal` is not a number the CPU knows

`decimal` is perfect for money because it's exact, but there's no hardware for it. It's 16 bytes: a 96-bit integer plus a scale (how many digits follow the point). Adding two `decimal`s is a function call that lines up the scales and adds with carries across three 32-bit parts. Adding two `long`s is one instruction.

> **Spot it in code review:** a list of objects scanned once per widget, chart or report row. Each query looks cheap; the cost is the number of times the same list is walked.

Press **Run** to see the timing, then move on to level 2.
