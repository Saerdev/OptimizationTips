### Only compare bookings that could clash

Two bookings in different rooms can never clash, so there's no point comparing them. Group the bookings by room once, then run the **same** check as before, but only against the bookings in the same room:

```js
const byRoom = Map.groupBy(bookings, (b) => b.room);
for (const roomBookings of byRoom.values())
  for (const booking of roomBookings)
    roomBookings.some((other) => /* different id, overlapping */);
```

`Map.groupBy` walks the array once and puts each booking into an array keyed by room name. The room comparison has disappeared from the inner check: everything in a group is in the same room by construction.

| | Pair checks at 2,500 bookings |
|---|---|
| Level 1 | up to 6,250,000 |
| Level 2 | up to ~520,000 (12 rooms × ~210 × ~210) |

That's the most common fix for a quadratic loop, and it's a good one: **partition the data by something that must match**, so you only compare items that can possibly go together. It cuts the work by roughly the number of rooms.

> `Map.groupBy` is fairly new (2024). On older runtimes, build the `Map` yourself: `get` the room's array, create it if it's missing, `push`.

### Why it's still not the answer

Inside each room it's still every booking against every other booking: **O(k²)** for a room with k bookings. We divided the work by 12; we didn't change its shape. The export only grows (a year of bookings, or one busy room with thousands of them) and we're back where we started. Switch the size to 5,000: the time still roughly quadruples.

And look at what the inner check actually does: it compares a Monday-morning meeting with every meeting in that room on every other day. Almost all of those answers are obviously "no". If the bookings were in time order, we'd only need to look nearby.
