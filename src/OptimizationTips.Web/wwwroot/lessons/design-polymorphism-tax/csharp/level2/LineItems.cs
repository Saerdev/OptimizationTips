// The same class hierarchy as before: every kind of charge is still a LineItem subclass, and code
// that handles "a line" (the invoice PDF, the API) still works with LineItem. What changed is the
// Ledger: it keeps each kind in its own list, so the billing run knows the exact type it loops over.

public sealed class Invoice
{
    public int Id { get; init; }
    public int DiscountBasisPoints { get; init; }
    public int Region { get; init; }

    // Filled in by the billing run.
    public long Subtotal { get; set; }
    public long Discount { get; set; }
    public long Tax { get; set; }
    public long Total => Subtotal - Discount + Tax;

    public void ResetTotals() => Subtotal = Discount = Tax = 0;
}

public abstract class LineItem
{
    protected LineItem(Invoice invoice) => Invoice = invoice;

    public Invoice Invoice { get; }

    public abstract long Amount();                        // in cents, before discount and tax
    public virtual bool IsDiscountable => false;
    public virtual TaxCategory TaxCategory => TaxCategory.Standard;
    public abstract RevenueAccount Account { get; }
    public virtual int CommissionBasisPoints => 0;        // sales commission rate for this kind

    // The rules every kind shares, written once here. They're virtual so a kind with special
    // rules (a credit that reverses tax differently, a fee with a minimum) can override them.
    public virtual long Discount() =>
        IsDiscountable ? Rules.Percent(Amount(), Invoice.DiscountBasisPoints) : 0;

    public virtual long NetAmount() => Amount() - Discount();

    public virtual long Tax(TaxTable taxes) =>
        Rules.Percent(NetAmount(), taxes.RateFor(Invoice.Region, TaxCategory));

    public virtual long Commission() => Rules.Percent(NetAmount(), CommissionBasisPoints);

    // Revenue recognized this month. Most kinds are earned when billed; see SubscriptionLine.
    public virtual long RecognizedNow() => NetAmount();
}

public sealed class TaxTable(int[,] basisPoints)
{
    public int RateFor(int region, TaxCategory category) => basisPoints[region, (int)category];
}

public sealed class SubscriptionLine(Invoice invoice, int seats, long pricePerSeat, int months) : LineItem(invoice)
{
    public override long Amount() => seats * pricePerSeat * months;
    public override bool IsDiscountable => true;
    public override RevenueAccount Account => RevenueAccount.Subscriptions;
    public override int CommissionBasisPoints => 800;
    // Billed for several months up front, earned one month at a time.
    public override long RecognizedNow() => NetAmount() / months;
}

public sealed class UsageLine(Invoice invoice, int calls, long pricePer1000, long overagePer1000) : LineItem(invoice)
{
    public override long Amount()
    {
        long included = Math.Min(calls, Rules.UsageIncludedCalls);
        long overage = calls - included;
        return (included * pricePer1000 + overage * overagePer1000) / 1000;
    }
    public override RevenueAccount Account => RevenueAccount.Usage;
    public override int CommissionBasisPoints => 300;
}

public sealed class OneTimeFeeLine(Invoice invoice, long fee) : LineItem(invoice)
{
    public override long Amount() => fee;
    public override RevenueAccount Account => RevenueAccount.Services;
}

public sealed class SupportPlanLine(Invoice invoice, long monthlyBase, int incidents, long perIncident) : LineItem(invoice)
{
    public override long Amount() => monthlyBase + incidents * perIncident;
    public override bool IsDiscountable => true;
    public override TaxCategory TaxCategory => TaxCategory.Exempt;
    public override RevenueAccount Account => RevenueAccount.Support;
    public override int CommissionBasisPoints => 400;
}

public sealed class HardwareLine(Invoice invoice, int units, long unitPrice, long shipping) : LineItem(invoice)
{
    public override long Amount() => units * unitPrice + shipping;
    public override TaxCategory TaxCategory => TaxCategory.Reduced;
    public override RevenueAccount Account => RevenueAccount.Hardware;
    public override int CommissionBasisPoints => 200;
}

public sealed class CreditLine(Invoice invoice, long credit) : LineItem(invoice)
{
    public override long Amount() => -credit;
    public override RevenueAccount Account => RevenueAccount.Credits;
    public override int CommissionBasisPoints => 800;   // a credit claws commission back
}

public sealed class Ledger
{
    public List<Invoice> Invoices { get; } = new();
    public TaxTable Taxes { get; private set; }

    // One homogeneous list per kind. The classes are sealed, so a call on an element of
    // List<SubscriptionLine> can only ever mean SubscriptionLine's method.
    public List<SubscriptionLine> Subscriptions { get; } = new();
    public List<UsageLine> Usage { get; } = new();
    public List<OneTimeFeeLine> Fees { get; } = new();
    public List<SupportPlanLine> SupportPlans { get; } = new();
    public List<HardwareLine> Hardware { get; } = new();
    public List<CreditLine> Credits { get; } = new();

    // For code that wants every line regardless of kind (in kind order, not invoice order).
    public IEnumerable<LineItem> AllLines() =>
        Subscriptions.Concat<LineItem>(Usage).Concat(Fees).Concat(SupportPlans).Concat(Hardware).Concat(Credits);

    public static Ledger Load(BillingData data)
    {
        var ledger = new Ledger { Taxes = new TaxTable(data.TaxRateBasisPoints) };
        foreach (var row in data.Invoices)
            ledger.Invoices.Add(new Invoice { Id = row.Id, DiscountBasisPoints = row.DiscountBasisPoints, Region = row.Region });

        // One kind at a time, so each list is filled (and its objects allocated) in one go.
        Invoice InvoiceOf(LineRow row) => ledger.Invoices[row.Invoice];
        IEnumerable<LineRow> Rows(LineKind kind) => data.Lines.Where(r => r.Kind == kind);

        ledger.Subscriptions.AddRange(Rows(LineKind.Subscription).Select(r => new SubscriptionLine(InvoiceOf(r), r.Quantity, r.UnitPriceCents, (int)r.Extra)));
        ledger.Usage.AddRange(Rows(LineKind.Usage).Select(r => new UsageLine(InvoiceOf(r), r.Quantity, r.UnitPriceCents, r.Extra)));
        ledger.Fees.AddRange(Rows(LineKind.OneTimeFee).Select(r => new OneTimeFeeLine(InvoiceOf(r), r.UnitPriceCents)));
        ledger.SupportPlans.AddRange(Rows(LineKind.SupportPlan).Select(r => new SupportPlanLine(InvoiceOf(r), r.UnitPriceCents, r.Quantity, r.Extra)));
        ledger.Hardware.AddRange(Rows(LineKind.Hardware).Select(r => new HardwareLine(InvoiceOf(r), r.Quantity, r.UnitPriceCents, r.Extra)));
        ledger.Credits.AddRange(Rows(LineKind.Credit).Select(r => new CreditLine(InvoiceOf(r), r.UnitPriceCents)));
        return ledger;
    }
}
