function findConflicts(bookings) {
  const conflicts = [];

  for (const booking of bookings) {
    // Is there any *other* booking for the same room whose time overlaps this one?
    const clashes = bookings.some((other) =>
      other.id !== booking.id &&
      other.room === booking.room &&
      other.start < booking.end &&
      booking.start < other.end);

    if (clashes) conflicts.push(booking.id);
  }

  return conflicts;
}
