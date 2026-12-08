public static class Solution
{
    public static List<TileResult> BuildDashboard(List<Order> orders, List<Tile> tiles)
    {
        var results = new List<TileResult>(tiles.Count);
        foreach (var tile in tiles)
        {
            // Build the tile's query from its filters, like any search screen would.
            IEnumerable<Order> query = orders;
            if (tile.Region != null)
                query = query.Where(o => o.Region == tile.Region);
            if (tile.Status != null)
                query = query.Where(o => o.Status == tile.Status);
            query = query.Where(o => o.CreatedAt >= tile.From && o.CreatedAt < tile.To);

            if (!tile.ByMonth)
            {
                results.Add(new TileResult(tile.Title, query.Sum(o => o.Amount), []));
                continue;
            }

            // One bar per month: group the matches by how many months after From they fall.
            var months = new decimal[tile.MonthCount];
            var byMonth = query.GroupBy(o =>
                (o.CreatedAt.Year - tile.From.Year) * 12 + o.CreatedAt.Month - tile.From.Month);
            foreach (var month in byMonth)
                months[month.Key] = month.Sum(o => o.Amount);

            results.Add(new TileResult(tile.Title, months.Sum(), months));
        }
        return results;
    }
}
