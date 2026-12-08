public static class Solution
{
    public static RestockReport ProcessSales(Sale[] sales)
    {
        // Units sold so far, per store and product. The key looks like "17-342".
        var unitsSold = new Dictionary<string, int>();

        long totalUnits = 0, checksum = 0;
        int restocks = 0;

        foreach (var sale in sales)
        {
            // A new string for every sale: format two ints, allocate, then hash every character
            // (twice: once to read the old total, once more to store the new one).
            string key = $"{sale.StoreId}-{sale.ProductId}";

            unitsSold.TryGetValue(key, out int before);
            int after = before + sale.Quantity;
            unitsSold[key] = after;

            totalUnits += sale.Quantity;

            // Crossed into a new shelf's worth of sales? Then that shelf needs restocking.
            if (before / Catalog.ShelfSize != after / Catalog.ShelfSize)
            {
                restocks++;
                checksum += (sale.StoreId * 10_000L + sale.ProductId) * (restocks % 7 + 1);
            }
        }

        return new RestockReport(sales.Length, totalUnits, restocks, checksum);
    }
}
