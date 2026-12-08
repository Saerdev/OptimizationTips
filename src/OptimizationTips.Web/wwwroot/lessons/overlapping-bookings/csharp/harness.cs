// The harness builds the test data and calls your Solution. It's identical for every level,
// so the timings compare like with like. Setup is not timed; Execute is.

// A booking holds its room from Start (inclusive) up to End (exclusive): [Start, End).
// A 10:00-11:00 booking and an 11:00-12:00 booking in the same room do NOT overlap.
public sealed record Booking(int Id, string Room, DateTime Start, DateTime End);

public static class Harness
{
    const int RoomCount = 12;

    // size = number of bookings, spread over 12 meeting rooms. The calendar window grows
    // with the size (about 2 bookings per room per day), like a longer export would.
    public static List<Booking> Setup(int size)
    {
        var random = new Random(42);
        var rooms = new string[RoomCount];
        for (int r = 0; r < RoomCount; r++)
            rooms[r] = $"Room {r / 4 + 1}.{r % 4 + 1:D2}"; // "Room 1.01" ... "Room 3.04"

        int days = Math.Max(1, size / (RoomCount * 2));
        var firstDay = new DateTime(2026, 1, 5, 0, 0, 0, DateTimeKind.Utc);

        var bookings = new List<Booking>(size);
        for (int id = 1; id <= size; id++)
        {
            var start = firstDay
                .AddDays(random.Next(days))
                .AddMinutes(8 * 60 + random.Next(36) * 15);               // 08:00 to 16:45, on the quarter hour
            var end = start.AddMinutes((random.Next(8) + 1) * 15);        // 15 minutes to 2 hours
            bookings.Add(new Booking(id, rooms[random.Next(RoomCount)], start, end));
        }

        return bookings;
    }

    // The ids of every booking that overlaps at least one other booking in the same room, in any order.
    public static List<int> Execute(List<Booking> bookings) =>
        Solution.FindConflicts(bookings);

    public static string Describe(List<int> conflictIds)
    {
        // Sort a copy, so levels that find the same conflicts in a different order still agree.
        var ids = conflictIds.ToArray();
        Array.Sort(ids);

        long checksum = 0;
        for (int i = 0; i < ids.Length; i++)
            checksum += (long)ids[i] * (i % 7 + 1);

        return ids.Length == 0
            ? "0 conflicting bookings"
            : $"{ids.Length} conflicting bookings, lowest id {ids[0]}, highest id {ids[^1]}, checksum {checksum}";
    }
}
