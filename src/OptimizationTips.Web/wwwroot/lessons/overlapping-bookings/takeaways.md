## Takeaways

- **"Compare every pair" is O(n²).** A `foreach` with an `Any`/`Where`/`some`/`filter` over the same collection inside it compares every item with every other one. Double the data, quadruple the time.
- **Partition before you compare.** If only items with the same key can match (same room, same customer, same day), group by that key first. It divides the work by the number of groups, but each group is still quadratic, so it helps less and less as the groups grow.
- **Sorting turns "find all overlaps" into "look at your neighbours".** Once intervals are ordered by start time, a booking clashes with something earlier only if it starts before the latest end seen so far, and with something later only if the *next* booking starts before it ends. One sort, one pass: O(n log n).
- **Write the overlap test once and get it right.** For half-open intervals it's `a.Start < b.End && b.Start < a.End`. Using `<=` there would flag back-to-back meetings as clashes.
- **The same sweep answers lots of questions:** merging overlapping time ranges, finding the maximum number of rooms in use at once, checking shift rotas for gaps, detecting overlapping price periods or IP ranges.

### When *not* to bother

If you're checking **one new booking** against a room's existing bookings for a single day, a simple loop over a handful of items is perfect: there's nothing to sort and nothing to gain. And if the bookings live in a database, let it do the work: an indexed query for `Room = @room AND Start < @end AND End > @start` checks a new booking in milliseconds, and PostgreSQL can even enforce "no overlaps" for you with an exclusion constraint. The sweep is for when you have a big batch of intervals in memory and need *all* the clashes at once.
