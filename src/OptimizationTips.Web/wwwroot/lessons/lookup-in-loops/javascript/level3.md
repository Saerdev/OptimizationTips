### Don't build what you don't need

Level 2 still builds an array of orders for every customer, then runs `reduce` over each one. We never need the orders, only a total, so this version keeps **one number per customer** and adds to it in a single pass.

- No intermediate arrays: less memory, less work for the garbage collector.
- Plain `for` loops instead of callbacks. Modern engines inline small callbacks well, so this matters less than it used to, but in hot code a simple loop is never slower.
- `new Array(customers.length)` pre-sizes the result.

The complexity is still O(c + o). Big-O tells you how code *scales*; constant factors like allocations decide how fast it is at a given size.
