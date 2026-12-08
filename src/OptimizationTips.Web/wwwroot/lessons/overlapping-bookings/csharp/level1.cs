public static class Solution
{
    public static List<int> FindConflicts(List<Booking> bookings)
    {
        var conflicts = new List<int>();

        foreach (var booking in bookings)
        {
            // Is there any *other* booking for the same room whose time overlaps this one?
            bool clashes = bookings.Any(other =>
                other.Id != booking.Id &&
                other.Room == booking.Room &&
                other.Start < booking.End &&
                booking.Start < other.End);

            if (clashes)
                conflicts.Add(booking.Id);
        }

        return conflicts;
    }
}
