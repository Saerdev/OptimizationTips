### Sort, then only look at your neighbours

If a room's bookings are in order of start time, you don't need to compare a booking with everything else. Walk through them once, remembering the **latest end time** seen so far:

1. **Clash with an earlier booking?** Everything before this one started at or before it. If any of them is still running, the one that ends latest is. So: `booking.start < latestEndSoFar`.
2. **Clash with a later booking?** Everything after this one starts at or after it. The *next* booking starts earliest, so if it doesn't start before this one ends, nothing later does either. So: `roomBookings[i + 1].start < booking.end`.

That's two comparisons per booking, after one sort per room: **O(n log n)** in total.

| Booking | Time | Latest end before it | Next starts | Clash? |
|---|---|---|---|---|
| A | 09:00–10:00 | (none) | 09:30 | yes: B starts before A ends |
| B | 09:30–09:45 | 10:00 | 10:00 | yes: starts before 10:00 |
| C | 10:00–10:45 | 10:00 | 11:00 | no: 10:00 is not *before* 10:00 |
| D | 11:00–11:30 | 10:45 | (none) | no |

A is caught by rule 2 and B by rule 1, and C is correctly back-to-back with A. Every clash has an earlier and a later booking, and each rule catches one side of it, even when one long booking overlaps several short ones.

| | Work at 2,500 bookings |
|---|---|
| Level 1 | up to 6,250,000 pair checks |
| Level 2 | up to ~520,000 pair checks |
| Level 3 | ~20,000 comparisons to sort + 5,000 to sweep |

The sort is the most expensive part now, and it's cheap. Double the data and the time roughly doubles, instead of quadrupling.

### Gotchas

- **`sort()` sorts in place.** That's fine here: `Map.groupBy` built these arrays for us, so we're only reordering our own copies (the booking objects themselves aren't changed). Sorting the caller's `bookings` array directly would reorder their data; use `toSorted()` or copy first.
- **Always pass a comparator.** Without one, `sort()` compares elements as *strings*. `(a, b) => a.start - b.start` sorts numbers correctly.
- **Equal start times.** Two bookings starting at 09:00 both get flagged: the first by rule 2, the second by rule 1. Ties don't need special handling, which is worth checking whenever you write a sweep.
- **Bad data.** Rule 2 relies on every booking ending after it starts. A zero-length or backwards booking (`end <= start`) would break that, so validate it on the way in; you want to know about those anyway.
- **It finds *which* bookings clash, not *with whom*.** If the report needs every clashing pair, keep a list of "still running" bookings as you sweep and report against those.

Press **Benchmark** to compare all three levels.
