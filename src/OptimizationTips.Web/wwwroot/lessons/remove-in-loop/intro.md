## The ticket

> **OPS-1187:** The nightly fulfilment job sometimes sends cancelled orders to the warehouse. Strip them out of the batch before it's exported.

The batch is already in memory as a list of orders, and the export code downstream holds a reference to that same list, so the cleanest fix is to remove the cancelled orders from it **in place**. You write a loop that checks each order and removes the cancelled ones. It's three lines long, the unit test with a dozen orders passes, and the job goes back into the schedule.

A few weeks later a big sale doubles the order volume, and the clean-up step, which used to take a moment, is now the slowest part of the whole job.

The loop goes over the orders once. The surprise is that **removing one item from the middle of a list is itself a loop** over the list, and you're doing it thousands of times.

### What you'll learn

- Why `Remove` / `RemoveAt` (C#) and `splice` (JavaScript) cost O(n) each, not O(1)
- Why removing inside a loop is O(n²), even when the loop itself is O(n)
- The backwards-loop trick, and why it's better but still quadratic
- Compacting a list in one pass with a read and a write position (`RemoveAll`, or by hand)
