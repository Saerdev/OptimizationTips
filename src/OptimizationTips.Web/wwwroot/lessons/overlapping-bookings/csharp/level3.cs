public static class Solution
{
    public static List<int> FindConflicts(List<Booking> bookings)
    {
        var conflicts = new List<int>();

        foreach (var room in bookings.GroupBy(b => b.Room))
        {
            // Put the room's calendar in order: earliest start first.
            var sorted = room.OrderBy(b => b.Start).ToList();

            // Latest end time of everything that started before the current booking.
            var latestEndSoFar = DateTime.MinValue;

            for (int i = 0; i < sorted.Count; i++)
            {
                var booking = sorted[i];

                // Clashes with something that started earlier: one of them is still running.
                bool clashesWithEarlier = booking.Start < latestEndSoFar;

                // Clashes with something that starts later: the very next booking starts
                // earliest of those, so it's the only one we need to check.
                bool clashesWithLater = i + 1 < sorted.Count && sorted[i + 1].Start < booking.End;

                if (clashesWithEarlier || clashesWithLater)
                    conflicts.Add(booking.Id);

                if (booking.End > latestEndSoFar)
                    latestEndSoFar = booking.End;
            }
        }

        return conflicts;
    }
}
