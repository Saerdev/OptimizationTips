## The ticket

> **ROOMS-418:** Before we switch over to the new booking system, flag every booking in the export that clashes with another booking for the same room.

The old room-booking tool never checked for double bookings, so after years of use the export is full of them. Facilities wants a report before the migration: the **id of every booking that overlaps at least one other booking in the same room**, so someone can sort them out by hand.

Bookings are half-open intervals, `[Start, End)`: a room is busy from the start time up to, but not including, the end time. A 10:00–11:00 meeting followed by an 11:00–12:00 meeting in the same room is back-to-back, **not** a clash.

The first version is the definition turned straight into code: for each booking, check whether any other booking is in the same room and overlaps it. It works on the test export with 50 bookings. On the real export, a few thousand bookings across a dozen rooms, it takes long enough that people start asking whether it has hung. And the plan is to run it on every new booking once the system is live.

### What you'll learn

- Why "compare every item with every other item" is O(n²), even when it's one line of LINQ
- Partitioning first (by room) so you only compare items that *could* match, and why that's still quadratic
- The **sort and sweep** pattern: once intervals are sorted by start time, each one only needs to be compared with its neighbours
- Getting edge cases right: touching intervals, equal start times, and one long booking that overlaps many short ones
