public static class Solution
{
    public static List<TileResult> BuildDashboard(List<Order> orders, List<Tile> tiles)
    {
        var results = new List<TileResult>(tiles.Count);
        if (tiles.Count == 0) return results;

        int windowStart = int.MaxValue, windowEnd = int.MinValue;
        foreach (var tile in tiles)
        {
            windowStart = Math.Min(windowStart, DayNumber(tile.From));
            windowEnd = Math.Max(windowEnd, DayNumber(tile.To));
        }
        int windowDays = windowEnd - windowStart;

        // 1. Same single pass as level 3, plus a count of orders per day of the window.
        var span = CollectionsMarshal.AsSpan(orders);
        var region = new byte[span.Length];
        var status = new byte[span.Length];
        var day = new int[span.Length];         // relative to windowStart this time
        var cents = new long[span.Length];
        var regionCodes = new Dictionary<string, int>();
        var dayStart = new int[windowDays + 1]; // will become: rows of day k are dayStart[k] .. dayStart[k + 1]
        int rows = 0;

        for (int i = 0; i < span.Length; i++)
        {
            var o = span[i];
            int d = DayNumber(o.CreatedAt) - windowStart;
            if ((uint)d >= (uint)windowDays) continue;

            if (!regionCodes.TryGetValue(o.Region, out int code))
            {
                code = regionCodes.Count; // fine for up to 256 regions
                regionCodes.Add(o.Region, code);
            }
            region[rows] = (byte)code;
            status[rows] = (byte)o.Status;
            day[rows] = d;
            cents[rows] = (long)(o.Amount * 100);
            rows++;
            dayStart[d + 1]++;
        }

        // 2. Sort the rows by day with a counting sort: turn the counts into start positions,
        //    then copy every row into the next free slot of its day. Two linear passes, no comparisons.
        for (int k = 1; k <= windowDays; k++)
            dayStart[k] += dayStart[k - 1];

        var next = dayStart[..windowDays];
        var sortedRegion = new byte[rows];
        var sortedStatus = new byte[rows];
        var sortedCents = new long[rows];
        for (int i = 0; i < rows; i++)
        {
            int row = next[day[i]]++;
            sortedRegion[row] = region[i];
            sortedStatus[row] = status[i];
            sortedCents[row] = cents[i];
        }

        // 3. A date range is now one contiguous block of rows: no date test per row at all.
        foreach (var tile in tiles)
        {
            int wantRegion = tile.Region == null ? -1
                : regionCodes.TryGetValue(tile.Region, out int code) ? code
                : 256; // a region with no orders: matches nothing
            int wantStatus = tile.Status is OrderStatus s ? (int)s : -1;

            long SumDays(DateTime from, DateTime to) => SumRows(
                sortedRegion, sortedStatus, sortedCents,
                dayStart[DayNumber(from) - windowStart], dayStart[DayNumber(to) - windowStart],
                wantRegion, wantStatus);

            if (!tile.ByMonth)
            {
                results.Add(new TileResult(tile.Title, SumDays(tile.From, tile.To) / 100m, []));
                continue;
            }

            // Monthly bars: each month is its own block of rows, so there's no month lookup per row either.
            var months = new decimal[tile.MonthCount];
            long total = 0;
            for (int m = 0; m < months.Length; m++)
            {
                long monthCents = SumDays(tile.From.AddMonths(m), tile.From.AddMonths(m + 1));
                months[m] = monthCents / 100m;
                total += monthCents;
            }
            results.Add(new TileResult(tile.Title, total / 100m, months));
        }
        return results;
    }

    static long SumRows(byte[] region, byte[] status, long[] cents, int first, int last, int wantRegion, int wantStatus)
    {
        long sum = 0;
        for (int i = first; i < last; i++)
        {
            if ((wantRegion < 0 || region[i] == wantRegion) && (wantStatus < 0 || status[i] == wantStatus))
                sum += cents[i];
        }
        return sum;
    }

    // Tiles start and end at midnight, so comparing whole days gives the same answer as comparing DateTimes.
    static int DayNumber(DateTime time) => (int)(time.Ticks / TimeSpan.TicksPerDay);
}
