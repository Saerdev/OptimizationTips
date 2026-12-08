### The original: every booking against every booking

The code reads exactly like the ticket: *for each booking, is there **some** other booking in the same room that overlaps it?* The overlap test itself is correct, and worth memorising:

```js
other.start < booking.end && booking.start < other.end   // half-open: touching is not overlapping
```

The trouble is `some()`. It looks like a single check, but it's a loop over **the whole array**, calling your arrow function once per element, and it runs once per booking:

```js
for (const booking of bookings)          // n times...
  for (const other of bookings)          // ...up to n times each
    if (/* same room, overlapping */) ...
```

### Adding it up

At the default size (2,500 bookings) that's up to **6.25 million** callback calls, each one comparing ids, room names and timestamps. `some()` stops at the first clash it finds, which helps a little for bookings that do clash, but every booking with *no* clash (about two thirds of them here, and hopefully far more in real life) has to be checked against all 2,500.

Most of that work is pointless: 11 out of 12 comparisons are against a booking in a different room, which could never clash. We're paying to rule them out one at a time.

Doubling the data quadruples the time. Switch to 5,000 bookings and run it again.

> **Spot it in code review:** a loop over an array with `some`, `find`, `filter`, `includes` or `findIndex` over **the same array** inside it.

Press **Run** to see the timing, then move on to level 2.
