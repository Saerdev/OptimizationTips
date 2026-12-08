public static class Solution
{
    public static RestockReport ProcessSales(Sale[] sales)
    {
        // The key is the pair itself. A ValueTuple is a struct: it's stored inline in the
        // dictionary's entries, so building one allocates nothing.
        var unitsSold = new Dictionary<(int StoreId, int ProductId), int>();

        long totalUnits = 0, checksum = 0;
        int restocks = 0;

        foreach (var sale in sales)
        {
            var key = (sale.StoreId, sale.ProductId);

            // One hash lookup that hands back a reference to the value's slot (adding a 0 if the
            // key is new), instead of TryGetValue followed by a second lookup to store the result.
            ref int units = ref CollectionsMarshal.GetValueRefOrAddDefault(unitsSold, key, out _);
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
