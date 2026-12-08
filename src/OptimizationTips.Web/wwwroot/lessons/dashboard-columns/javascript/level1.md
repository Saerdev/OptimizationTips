### The original: filter() and reduce() per tile

Each tile builds its query from its filters, the way a search screen does: start with all orders, `filter` by region if the tile has one, then by status, then by date range. Then `reduce` the amounts into a total, or `Map.groupBy` month and `reduce` each group for the bar charts. It reads like the tile's description, and every number is right.

### What one page load does

Every tile scans the **whole** array. At the default size that's:

324 tiles × 600,000 orders = **194 million** visits to an order object

That's **O(t·n)**: *t* tiles times *n* orders. Each visit costs more than it looks:

- **Up to three passes, three new arrays.** Each `filter` calls its arrow function for every element and copies the survivors into a brand-new array, which the next `filter` walks again. For the busiest region, the first `filter` builds an array of about 140,000 orders just to throw it away. Over the whole page that's 882 temporary arrays.
- **The filters run in the order they were written.** Region and status come first; the date range, which rejects the most orders, comes last. Two out of three orders are older than any tile looks.
- **Dates are objects.** `o.createdAt >= tile.from` has to convert both `Date`s to numbers first.

### Why a visit to an object is expensive: cache lines

The CPU never reads memory one value at a time. It fetches **cache lines** of 64 bytes, and only data already in its caches is fast; a trip to main memory costs as much as a few hundred simple instructions.

An array of objects doesn't contain the objects. It holds **references** to them, and each order lives somewhere else on the heap. Following those references is called **pointer chasing**. This cache was filled channel by channel and then sorted by id, so neighbours in the array are usually far apart in memory. And `createdAt` is itself a reference to a separate `Date` object: one more hop, on every visit.

Each order has a dozen properties, but the dashboard needs four. The rest gets pulled into the cache anyway, because it shares the same lines. 600,000 fat objects (plus their `Date`s and order-number strings) are far more than the CPU can cache, so each page load drags them all through the cache **324 times**.

### What about money?

JavaScript has no `decimal`: every number is a 64-bit float, and `0.1 + 0.2` isn't `0.3`. That's why this cache keeps money as **integer cents** (`amountCents`). Floats add whole numbers exactly up to 2⁵³, so every sum here is exact. (The C# version of this lesson starts with `decimal`, which is exact but slow, and switches to integer cents later.)

> **Spot it in code review:** a big array of objects filtered once per widget, chart or report row. Each chain looks cheap; the cost is the number of times the same array is walked.

Press **Run** to see the timing, then move on to level 2.
