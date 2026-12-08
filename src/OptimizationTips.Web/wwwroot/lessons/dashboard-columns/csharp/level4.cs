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
        int statusCount = Enum.GetValues<OrderStatus>().Length;

        // 1. One pass over the objects, adding every order straight into a small table:
        //    cents per (region, day, status). For each region, slot (day + 1) * statusCount + status.
        var regionCodes = new Dictionary<string, int>();
        var totals = new List<long[]>(); // one array per region code
        foreach (var o in CollectionsMarshal.AsSpan(orders))
        {
            int d = DayNumber(o.CreatedAt) - windowStart;
            if ((uint)d >= (uint)windowDays) continue;

            if (!regionCodes.TryGetValue(o.Region, out int code))
            {
                code = regionCodes.Count;
                regionCodes.Add(o.Region, code);
                totals.Add(new long[(windowDays + 1) * statusCount]);
            }
            totals[code][(d + 1) * statusCount + (int)o.Status] += (long)(o.Amount * 100);
        }

        // 2. Prefix sums over the days: afterwards, slot k holds the total of days 0 .. k-1.
        //    So the total for days [from, to) is slot[to] - slot[from]: two reads, whatever the range.
        foreach (var cents in totals)
        {
            for (int i = statusCount; i < cents.Length; i++)
                cents[i] += cents[i - statusCount];
        }

        // 3. Every tile is now a handful of subtractions. The orders are never touched again.
        foreach (var tile in tiles)
        {
            // Which regions and statuses to add up: one of each, or all of them.
            int firstRegion = 0, lastRegion = totals.Count;
            if (tile.Region != null)
            {
                if (regionCodes.TryGetValue(tile.Region, out int code)) (firstRegion, lastRegion) = (code, code + 1);
                else lastRegion = 0; // a region with no orders
            }
            int firstStatus = 0, lastStatus = statusCount;
            if (tile.Status is OrderStatus s) (firstStatus, lastStatus) = ((int)s, (int)s + 1);

            long SumDays(DateTime from, DateTime to)
            {
                int fromSlot = (DayNumber(from) - windowStart) * statusCount;
                int toSlot = (DayNumber(to) - windowStart) * statusCount;
                long sum = 0;
                for (int r = firstRegion; r < lastRegion; r++)
                {
                    var cents = totals[r];
                    for (int st = firstStatus; st < lastStatus; st++)
                        sum += cents[toSlot + st] - cents[fromSlot + st];
                }
                return sum;
            }

            if (!tile.ByMonth)
            {
                results.Add(new TileResult(tile.Title, SumDays(tile.From, tile.To) / 100m, []));
                continue;
            }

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

    // Tiles start and end at midnight, so comparing whole days gives the same answer as comparing DateTimes.
    static int DayNumber(DateTime time) => (int)(time.Ticks / TimeSpan.TicksPerDay);
}
