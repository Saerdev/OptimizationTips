public static class Solution
{
    // Store and product IDs are both small, so the pair fits in a single int:
    // one "row" of ProductCount numbers per store. Different pairs always give different numbers.
    static int PackKey(int storeId, int productId) =>
        (storeId - 1) * Catalog.ProductCount + (productId - 1);

    public static RestockReport ProcessSales(Sale[] sales)
    {
        // Dictionary<int, ...> is about the cheapest dictionary there is: an int's hash code
        // is the int itself, and comparing two keys is a single instruction.
        var unitsSold = new Dictionary<int, int>();

        long totalUnits = 0, checksum = 0;
        int restocks = 0;

        foreach (var sale in sales)
        {
            int key = PackKey(sale.StoreId, sale.ProductId);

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
