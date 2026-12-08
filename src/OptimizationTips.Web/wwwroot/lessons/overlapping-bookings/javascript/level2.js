function findConflicts(bookings) {
  const conflicts = [];

  // Bookings in different rooms can never clash, so split them up by room first...
  const byRoom = Map.groupBy(bookings, (b) => b.room);

  for (const roomBookings of byRoom.values()) {
    // ...then run the same check as before, but only against this room's bookings.
    for (const booking of roomBookings) {
      const clashes = roomBookings.some((other) =>
        other.id !== booking.id &&
        other.start < booking.end &&
        booking.start < other.end);

      if (clashes) conflicts.push(booking.id);
    }
  }

  return conflicts;
}
