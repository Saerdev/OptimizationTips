public static class Solution
{
    // One row of the export, parsed.
    sealed record Payment(long OrderId, string CustomerId, string Currency, decimal Amount, string Status);

    public static ImportResult Import(string csv)
    {
        // Split the export into lines, and skip the header.
        var lines = csv.Split('\n', StringSplitOptions.RemoveEmptyEntries);

        var payments = new List<Payment>();
        foreach (var line in lines.Skip(1))
        {
            // orderId,customerId,currency,amount,status
            var fields = line.Split(',');
            payments.Add(new Payment(
                long.Parse(fields[0]),
                fields[1],
                fields[2],
                decimal.Parse(fields[3], CultureInfo.InvariantCulture), // decimal, never double, for money
                fields[4]));
        }

        var settled = payments
            .Where(p => p.Status == "settled")
            .GroupBy(p => p.Currency)
            .Select(g => new CurrencyTotal(g.Key, g.Count(), (long)(g.Sum(p => p.Amount) * 100)))
            .ToList();

        return new ImportResult(payments.Count, settled);
    }
}
