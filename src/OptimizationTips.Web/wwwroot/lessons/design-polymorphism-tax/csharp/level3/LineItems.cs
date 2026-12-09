// No class per kind of charge any more. What makes a kind different is split in two:
//   - its *rules* (discountable? which tax category? which account? commission rate? spread over
//     months?) are one row of data in a table, KindRules, instead of virtual members;
//   - its *price formula* is one loop in Billing.Price, picked once per kind, not once per line.
// The lines of each kind are stored as columns (one array per field), indexed by position.

public readonly record struct KindRules(
    bool Discountable, TaxCategory TaxCategory, RevenueAccount Account, int CommissionBasisPoints, bool SpreadOverMonths)
{
    // The whole hierarchy of level 1, as a table: one row per LineKind.
    public static readonly KindRules[] ByKind =
    [
        /* Subscription */ new(true,  TaxCategory.Standard, RevenueAccount.Subscriptions, 800, true),
        /* Usage        */ new(false, TaxCategory.Standard, RevenueAccount.Usage,         300, false),
        /* OneTimeFee   */ new(false, TaxCategory.Standard, RevenueAccount.Services,        0, false),
        /* SupportPlan  */ new(true,  TaxCategory.Exempt,   RevenueAccount.Support,       400, false),
        /* Hardware     */ new(false, TaxCategory.Reduced,  RevenueAccount.Hardware,      200, false),
        /* Credit       */ new(false, TaxCategory.Standard, RevenueAccount.Credits,       800, false),
    ];
}

// All lines of one kind, as columns. What Quantity, UnitPrice and Extra mean depends on the kind
// (see LineRow in the harness); Billing.Price knows the formula for each.
public sealed class LineBlock(LineKind kind, int count)
{
    public LineKind Kind { get; } = kind;
    public KindRules Rules { get; } = KindRules.ByKind[(int)kind];
    public int Count { get; } = count;
    public int[] Invoice { get; } = new int[count];      // index into the ledger's invoice columns
    public int[] Quantity { get; } = new int[count];
    public int[] UnitPrice { get; } = new int[count];
    public int[] Extra { get; } = new int[count];
}

public sealed class Ledger
{
    // Invoices as columns: row i is invoice i.
    public int[] InvoiceIds { get; private set; }
    public int[] DiscountBasisPoints { get; private set; }
    public int[] Region { get; private set; }
    public int[,] TaxRates { get; private set; }         // [region, TaxCategory]

    public LineBlock[] Blocks { get; private set; }      // one per LineKind

    public int InvoiceCount => InvoiceIds.Length;

    public static Ledger Load(BillingData data)
    {
        int kinds = KindRules.ByKind.Length;
        var counts = new int[kinds];
        foreach (var row in data.Lines)
            counts[(int)row.Kind]++;

        var blocks = new LineBlock[kinds];
        for (int k = 0; k < kinds; k++)
            blocks[k] = new LineBlock((LineKind)k, counts[k]);

        var filled = new int[kinds];
        foreach (var row in data.Lines)
        {
            var block = blocks[(int)row.Kind];
            int i = filled[(int)row.Kind]++;
            block.Invoice[i] = row.Invoice;
            block.Quantity[i] = row.Quantity;
            block.UnitPrice[i] = checked((int)row.UnitPriceCents);
            block.Extra[i] = checked((int)row.Extra);
        }

        return new Ledger
        {
            InvoiceIds = data.Invoices.Select(i => i.Id).ToArray(),
            DiscountBasisPoints = data.Invoices.Select(i => i.DiscountBasisPoints).ToArray(),
            Region = data.Invoices.Select(i => i.Region).ToArray(),
            TaxRates = data.TaxRateBasisPoints,
            Blocks = blocks,
        };
    }
}
