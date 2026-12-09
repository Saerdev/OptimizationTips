// The harness builds a month of invoice lines and loads them into your Ledger (not timed), then times
// Billing.Run: the month-end billing run. It's identical for every level.

public enum LineKind { Subscription, Usage, OneTimeFee, SupportPlan, Hardware, Credit }
public enum TaxCategory { Standard, Reduced, Exempt }
public enum RevenueAccount { Subscriptions, Usage, Services, Support, Hardware, Credits }

// One line as the order system exports it. What the numbers mean depends on the kind:
//   Subscription  Quantity = seats,     UnitPriceCents = per seat per month, Extra = months
//   Usage         Quantity = API calls, UnitPriceCents = per 1,000 calls,    Extra = per 1,000 calls above the plan
//   OneTimeFee    Quantity = 1,         UnitPriceCents = the fee
//   SupportPlan   Quantity = incidents, UnitPriceCents = monthly base,       Extra = per incident
//   Hardware      Quantity = units,     UnitPriceCents = per unit,           Extra = shipping
//   Credit        Quantity = 1,         UnitPriceCents = the credit (reduces the invoice)
public readonly record struct LineRow(LineKind Kind, int Invoice, int Quantity, long UnitPriceCents, long Extra);

// DiscountBasisPoints: the customer's contract discount (500 = 5%). Region picks the tax rates.
public readonly record struct InvoiceRow(int Id, int DiscountBasisPoints, int Region);

public sealed class BillingData
{
    public InvoiceRow[] Invoices { get; init; }
    public LineRow[] Lines { get; init; }           // in invoice order, as the order system exports them
    public int[,] TaxRateBasisPoints { get; init; } // [region, TaxCategory]
}

// TaxByCategory: tax per TaxCategory, for the tax return. CommissionCents: sales commission on net revenue.
// RecognizedCents: revenue recognized this month (a subscription billed for several months up front is
// recognized one month at a time).
public sealed record BillingResult(long[] InvoiceTotals, long[] RevenueByAccount, long[] TaxByCategory, long TaxCents, long DiscountCents,
                                   long CommissionCents, long RecognizedCents);

public static class Rules
{
    // Business rules shared by every level, so the cents come out identical.
    public const int UsageIncludedCalls = 100_000;     // calls per month at the plan rate

    public static long Percent(long cents, int basisPoints) => (cents * basisPoints + 5_000) / 10_000;
}

public static class Harness
{
    // size = invoice lines in the month; about 8 lines per invoice, 12 tax regions.
    public static Ledger Setup(int size)
    {
        var random = new Random(42);
        int invoiceCount = Math.Max(10, size / 8);
        var invoices = new InvoiceRow[invoiceCount];
        int[] discounts = [0, 0, 0, 250, 500, 1000, 1500];
        for (int i = 0; i < invoiceCount; i++)
            invoices[i] = new InvoiceRow(500_000 + i, discounts[random.Next(discounts.Length)], random.Next(12));

        var taxRates = new int[12, 3];
        for (int r = 0; r < 12; r++)
        {
            taxRates[r, (int)TaxCategory.Standard] = 1500 + random.Next(1000); // 15-25%
            taxRates[r, (int)TaxCategory.Reduced] = 500 + random.Next(500);    // 5-10%
            taxRates[r, (int)TaxCategory.Exempt] = 0;
        }

        var lines = new LineRow[size];
        int invoice = 0;
        for (int i = 0; i < size; i++)
        {
            if (i > 0 && random.Next(8) == 0 && invoice < invoiceCount - 1)
                invoice++;
            var kind = (LineKind)random.Next(6);
            lines[i] = kind switch
            {
                LineKind.Subscription => new LineRow(kind, invoice, random.Next(1, 200), random.Next(500, 5_000), random.Next(1, 13)),
                LineKind.Usage => new LineRow(kind, invoice, random.Next(0, 400_000), random.Next(10, 200), random.Next(5, 150)),
                LineKind.OneTimeFee => new LineRow(kind, invoice, 1, random.Next(1_000, 500_000), 0),
                LineKind.SupportPlan => new LineRow(kind, invoice, random.Next(0, 20), random.Next(5_000, 50_000), random.Next(1_000, 20_000)),
                LineKind.Hardware => new LineRow(kind, invoice, random.Next(1, 50), random.Next(2_000, 300_000), random.Next(0, 5_000)),
                _ => new LineRow(kind, invoice, 1, random.Next(100, 50_000), 0),
            };
        }

        var data = new BillingData { Invoices = invoices, Lines = lines, TaxRateBasisPoints = taxRates };
        // Loading is the level's own code: it builds the ledger the way its design wants it.
        return Ledger.Load(data);
    }

    public static BillingResult Execute(Ledger ledger) => Billing.Run(ledger);

    public static string Describe(BillingResult r)
    {
        long sum = 0, checksum = 0;
        for (int i = 0; i < r.InvoiceTotals.Length; i++)
        {
            sum += r.InvoiceTotals[i];
            checksum += r.InvoiceTotals[i] * (i % 97 + 1);
        }
        return $"{r.InvoiceTotals.Length} invoices, billed {sum / 100}.{Math.Abs(sum % 100):D2}, tax {r.TaxCents / 100} ({string.Join(" / ", r.TaxByCategory.Select(c => c / 100))}), " +
               $"discounts {r.DiscountCents / 100}, commission {r.CommissionCents / 100}, recognized {r.RecognizedCents / 100}, revenue by account: {string.Join(" ", r.RevenueByAccount.Select(c => c / 100))}, " +
               $"checksum {checksum}";
    }
}
