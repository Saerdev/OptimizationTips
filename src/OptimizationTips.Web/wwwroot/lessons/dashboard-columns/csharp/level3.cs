public static class Solution
{
    public static List<TileResult> BuildDashboard(List<Order> orders, List<Tile> tiles)
    {
        var results = new List<TileResult>(tiles.Count);
        if (tiles.Count == 0) return results;

        // The only days the dashboard can show: from the earliest tile start to the latest tile end.
        int windowStart = int.MaxValue, windowEnd = int.MinValue;
        foreach (var tile in tiles)
        {
            windowStart = Math.Min(windowStart, DayNumber(tile.From));
            windowEnd = Math.Max(windowEnd, DayNumber(tile.To));
        }

        // 1. One pass over the objects: copy the four fields the tiles use into four arrays,
        //    and only for orders inside the window. Everything else is never looked at again.
        var span = CollectionsMarshal.AsSpan(orders);
        var region = new byte[span.Length];   // a small code for the region, not the string
        var status = new byte[span.Length];   // the enum's value
        var day = new int[span.Length];       // days since 0001-01-01
        var cents = new long[span.Length];    // the amount in whole cents
        var regionCodes = new Dictionary<string, int>();
        int rows = 0;

        for (int i = 0; i < span.Length; i++)
        {
            var o = span[i];
            int d = DayNumber(o.CreatedAt);
            if (d < windowStart || d >= windowEnd) continue;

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
        }

        // Month number (year * 12 + month) of every day in the window, for the monthly bars.
        var monthOfDay = new int[windowEnd - windowStart];
        for (int d = 0; d < monthOfDay.Length; d++)
        {
            var date = new DateTime((windowStart + d) * TimeSpan.TicksPerDay);
            monthOfDay[d] = date.Year * 12 + date.Month;
        }

        // 2. Every tile is now a tight loop over small numbers in a few arrays.
        foreach (var tile in tiles)
        {
            int fromDay = DayNumber(tile.From), toDay = DayNumber(tile.To);
            int wantRegion = tile.Region == null ? -1
                : regionCodes.TryGetValue(tile.Region, out int code) ? code
                : 256; // a region with no orders: matches nothing
            int wantStatus = tile.Status is OrderStatus s ? (int)s : -1;
            bool byMonth = tile.ByMonth;
            int firstMonth = tile.From.Year * 12 + tile.From.Month;

            long total = 0;
            var monthCents = new long[byMonth ? tile.MonthCount : 0];

            for (int i = 0; i < rows; i++)
            {
                int d = day[i];
                if (d < fromDay || d >= toDay) continue;
                if (wantStatus >= 0 && status[i] != wantStatus) continue;
                if (wantRegion >= 0 && region[i] != wantRegion) continue;

                total += cents[i];
                if (byMonth)
                    monthCents[monthOfDay[d - windowStart] - firstMonth] += cents[i];
            }

            results.Add(new TileResult(tile.Title, total / 100m, Array.ConvertAll(monthCents, c => c / 100m)));
        }
        return results;
    }

    // Tiles start and end at midnight, so comparing whole days gives the same answer as comparing DateTimes.
    static int DayNumber(DateTime time) => (int)(time.Ticks / TimeSpan.TicksPerDay);
}
