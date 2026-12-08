public static class Solution
{
    public static RestockReport ProcessSales(Sale[] sales)
    {
        // 20 stores x 500 products is only 10,000 possible pairs, and the IDs are dense.
        // So skip hashing entirely: one int per pair in a flat array (40 KB), one row per store.
        // The index is exactly level 3's packed key.
        const int width = Catalog.ProductCount;
        var unitsSold = new int[Catalog.StoreCount * width];

        long totalUnits = 0, checksum = 0;
        int restocks = 0;

        foreach (var sale in sales)
        {
            // IDs start at 1, array indexes at 0.
            int index = (sale.StoreId - 1) * width + (sale.ProductId - 1);

            ref int units = ref unitsSold[index];
            int before = units;
            int after = before + sale.Quantity;
            units = after;

            totalUnits += sale.Quantity;

            if (before / Catalog.ShelfSize != after / Catalog.ShelfSize)
            {
                restocks++;
                checksum += (sale.StoreId * 10_000L + sale.ProductId) * (restocks % 7 + 1);
            }
        }

        return new RestockReport(sales.Length, totalUnits, restocks, checksum);
    }
}
