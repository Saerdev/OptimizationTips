// The harness builds the test data and calls your Solution. It's identical for every level,
// so the timings compare like with like. Setup is not timed; Execute is.

// Settled payments for one currency. AmountCents is exact: 1234.50 EUR is 123450.
public sealed record CurrencyTotal(string Currency, int Payments, long AmountCents);

// What the nightly import reports: how many rows it read, and the settled totals per currency.
public sealed record ImportResult(int Rows, List<CurrencyTotal> Settled);

public static class Harness
{
    static readonly string[] Currencies = ["EUR", "USD", "GBP", "CHF", "SEK", "NOK", "DKK", "PLN"];

    // size = number of payment rows in the export. The export is one big string:
    //
    //   orderId,customerId,currency,amount,status
    //   1000001,C04821,EUR,1234.50,settled
    //   1000002,C17730,USD,89.99,pending
    //   ...
    //
    // Lines end with '\n' (the last one too). Amounts always have exactly two decimals and use
    // '.' as the decimal separator. No quoted fields. About 80% of the payments are settled.
    public static string Setup(int size)
    {
        var random = new Random(42);
        var csv = new StringBuilder(size * 40);
        csv.Append("orderId,customerId,currency,amount,status\n");

        for (int i = 0; i < size; i++)
        {
            // Most payments are in euros and dollars, the rest spread over a few other currencies.
            int c = random.Next(20);
            string currency = Currencies[c < 8 ? 0 : c < 13 ? 1 : c < 15 ? 2 : c - 12];

            // Mostly small amounts, now and then a big one: 0.50 to 4,999.99.
            long cents = random.Next(10) == 0 ? random.Next(50, 500_000) : random.Next(50, 20_000);

            int s = random.Next(100);
            string status = s < 80 ? "settled" : s < 90 ? "pending" : s < 96 ? "refunded" : "failed";

            csv.Append(1_000_001 + i).Append(",C").Append(random.Next(100_000).ToString("D5"))
               .Append(',').Append(currency)
               .Append(',').Append(cents / 100).Append('.').Append((cents % 100).ToString("D2"))
               .Append(',').Append(status).Append('\n');
        }

        return csv.ToString();
    }

    public static ImportResult Execute(string csv) =>
        Solution.Import(csv);

    public static string Describe(ImportResult result)
    {
        var totals = result.Settled.OrderBy(t => t.Currency, StringComparer.Ordinal).ToList();
        long payments = totals.Sum(t => t.Payments);
        long checksum = 0;
        for (int i = 0; i < totals.Count; i++)
            checksum += totals[i].AmountCents * (i + 1) + totals[i].Payments;

        return $"{result.Rows} rows, {payments} settled: " +
               string.Join(", ", totals.Select(t => $"{t.Currency} {Money(t.AmountCents)}")) +
               $", checksum {checksum}";
    }

    static string Money(long cents) => $"{cents / 100}.{cents % 100:D2}";
}
