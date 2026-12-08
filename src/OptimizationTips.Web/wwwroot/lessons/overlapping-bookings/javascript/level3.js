function findConflicts(bookings) {
  const conflicts = [];
  const byRoom = Map.groupBy(bookings, (b) => b.room);

  for (const roomBookings of byRoom.values()) {
    // Put the room's calendar in order: earliest start first. Map.groupBy made this
    // array for us, so sorting it in place doesn't touch the caller's list.
    roomBookings.sort((a, b) => a.start - b.start);

    // Latest end time of everything that started before the current booking.
    let latestEndSoFar = -Infinity;

    for (let i = 0; i < roomBookings.length; i++) {
      const booking = roomBookings[i];

      // Clashes with something that started earlier: one of them is still running.
      const clashesWithEarlier = booking.start < latestEndSoFar;

      // Clashes with something that starts later: the very next booking starts
      // earliest of those, so it's the only one we need to check.
      const clashesWithLater = i + 1 < roomBookings.length && roomBookings[i + 1].start < booking.end;

      if (clashesWithEarlier || clashesWithLater) conflicts.push(booking.id);

      if (booking.end > latestEndSoFar) latestEndSoFar = booking.end;
    }
  }

  return conflicts;
}
