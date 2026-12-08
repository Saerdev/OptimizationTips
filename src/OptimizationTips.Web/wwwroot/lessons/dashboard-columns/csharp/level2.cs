public static class Solution
{
    public static List<TileResult> BuildDashboard(List<Order> orders, List<Tile> tiles)
    {
        var results = new List<TileResult>(tiles.Count);
        foreach (var tile in tiles)
        {
            // Read the filter once, into locals, instead of through `tile` for every order.
            DateTime from = tile.From, to = tile.To;
            string region = tile.Region;
            bool anyStatus = tile.Status == null;
            OrderStatus status = tile.Status.GetValueOrDefault();
            bool byMonth = tile.ByMonth;
            int firstMonth = from.Year * 12 + from.Month;

            decimal total = 0;
            decimal[] months = byMonth ? new decimal[tile.MonthCount] : [];

            foreach (var o in CollectionsMarshal.AsSpan(orders))
            {
                // Cheapest test first, and it rejects most orders: the date range.
                if (o.CreatedAt < from || o.CreatedAt >= to) continue;
                if (!anyStatus && o.Status != status) continue;
                if (region != null && o.Region != region) continue; // the string compare goes last

                total += o.Amount;
                if (byMonth)
                    months[o.CreatedAt.Year * 12 + o.CreatedAt.Month - firstMonth] += o.Amount;
            }

            results.Add(new TileResult(tile.Title, total, months));
        }
        return results;
    }
}
