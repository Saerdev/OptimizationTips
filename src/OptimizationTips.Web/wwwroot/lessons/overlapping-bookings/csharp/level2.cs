public static class Solution
{
    public static List<int> FindConflicts(List<Booking> bookings)
    {
        var conflicts = new List<int>();

        // Bookings in different rooms can never clash, so split them up by room first...
        foreach (var room in bookings.GroupBy(b => b.Room))
        {
            var roomBookings = room.ToList();

            // ...then run the same check as before, but only against this room's bookings.
            foreach (var booking in roomBookings)
            {
                bool clashes = roomBookings.Any(other =>
                    other.Id != booking.Id &&
                    other.Start < booking.End &&
                    booking.Start < other.End);

                if (clashes)
                    conflicts.Add(booking.Id);
            }
        }

        return conflicts;
    }
}
