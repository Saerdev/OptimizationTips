// The same seven steps, but each one loops over the kinds one list at a time. In a loop over
// List<HardwareLine>, every call (Amount, Discount, Tax, NetAmount, Commission, and the members
// they use inside) can only mean HardwareLine's version: the JIT calls them directly, inlines
// them, and folds IsDiscountable, TaxCategory and CommissionBasisPoints into constants.

public static class Billing
{
    public static BillingResult Run(Ledger ledger)
    {
        foreach (var invoice in ledger.Invoices)
            invoice.ResetTotals();

        AddSubtotals(ledger);
        ApplyDiscounts(ledger);
        ApplyTax(ledger);
        long[] revenue = AllocateRevenue(ledger);
        long commission = ComputeCommission(ledger);
        long recognized = RecognizeRevenue(ledger);
        long[] taxByCategory = FileTaxReturn(ledger);

        var totals = new long[ledger.Invoices.Count];
        long tax = 0, discounts = 0;
        for (int i = 0; i < totals.Length; i++)
        {
            var invoice = ledger.Invoices[i];
            totals[i] = invoice.Total;
            tax += invoice.Tax;
            discounts += invoice.Discount;
        }
        return new BillingResult(totals, revenue, taxByCategory, tax, discounts, commission, recognized);
    }

    static void AddSubtotals(Ledger l)
    {
        foreach (var line in l.Subscriptions) line.Invoice.Subtotal += line.Amount();
        foreach (var line in l.Usage) line.Invoice.Subtotal += line.Amount();
        foreach (var line in l.Fees) line.Invoice.Subtotal += line.Amount();
        foreach (var line in l.SupportPlans) line.Invoice.Subtotal += line.Amount();
        foreach (var line in l.Hardware) line.Invoice.Subtotal += line.Amount();
        foreach (var line in l.Credits) line.Invoice.Subtotal += line.Amount();
    }

    static void ApplyDiscounts(Ledger l)
    {
        foreach (var line in l.Subscriptions) line.Invoice.Discount += line.Discount();
        foreach (var line in l.Usage) line.Invoice.Discount += line.Discount();
        foreach (var line in l.Fees) line.Invoice.Discount += line.Discount();
        foreach (var line in l.SupportPlans) line.Invoice.Discount += line.Discount();
        foreach (var line in l.Hardware) line.Invoice.Discount += line.Discount();
        foreach (var line in l.Credits) line.Invoice.Discount += line.Discount();
    }

    static void ApplyTax(Ledger l)
    {
        var taxes = l.Taxes;
        foreach (var line in l.Subscriptions) line.Invoice.Tax += line.Tax(taxes);
        foreach (var line in l.Usage) line.Invoice.Tax += line.Tax(taxes);
        foreach (var line in l.Fees) line.Invoice.Tax += line.Tax(taxes);
        foreach (var line in l.SupportPlans) line.Invoice.Tax += line.Tax(taxes);
        foreach (var line in l.Hardware) line.Invoice.Tax += line.Tax(taxes);
        foreach (var line in l.Credits) line.Invoice.Tax += line.Tax(taxes);
    }

    static long[] AllocateRevenue(Ledger l)
    {
        var revenue = new long[Enum.GetValues<RevenueAccount>().Length];
        foreach (var line in l.Subscriptions) revenue[(int)line.Account] += line.NetAmount();
        foreach (var line in l.Usage) revenue[(int)line.Account] += line.NetAmount();
        foreach (var line in l.Fees) revenue[(int)line.Account] += line.NetAmount();
        foreach (var line in l.SupportPlans) revenue[(int)line.Account] += line.NetAmount();
        foreach (var line in l.Hardware) revenue[(int)line.Account] += line.NetAmount();
        foreach (var line in l.Credits) revenue[(int)line.Account] += line.NetAmount();
        return revenue;
    }

    static long ComputeCommission(Ledger l)
    {
        long total = 0;
        foreach (var line in l.Subscriptions) total += line.Commission();
        foreach (var line in l.Usage) total += line.Commission();
        foreach (var line in l.Fees) total += line.Commission();
        foreach (var line in l.SupportPlans) total += line.Commission();
        foreach (var line in l.Hardware) total += line.Commission();
        foreach (var line in l.Credits) total += line.Commission();
        return total;
    }

    static long RecognizeRevenue(Ledger l)
    {
        long total = 0;
        foreach (var line in l.Subscriptions) total += line.RecognizedNow();
        foreach (var line in l.Usage) total += line.RecognizedNow();
        foreach (var line in l.Fees) total += line.RecognizedNow();
        foreach (var line in l.SupportPlans) total += line.RecognizedNow();
        foreach (var line in l.Hardware) total += line.RecognizedNow();
        foreach (var line in l.Credits) total += line.RecognizedNow();
        return total;
    }

    static long[] FileTaxReturn(Ledger l)
    {
        var taxes = l.Taxes;
        var byCategory = new long[Enum.GetValues<TaxCategory>().Length];
        foreach (var line in l.Subscriptions) byCategory[(int)line.TaxCategory] += line.Tax(taxes);
        foreach (var line in l.Usage) byCategory[(int)line.TaxCategory] += line.Tax(taxes);
        foreach (var line in l.Fees) byCategory[(int)line.TaxCategory] += line.Tax(taxes);
        foreach (var line in l.SupportPlans) byCategory[(int)line.TaxCategory] += line.Tax(taxes);
        foreach (var line in l.Hardware) byCategory[(int)line.TaxCategory] += line.Tax(taxes);
        foreach (var line in l.Credits) byCategory[(int)line.TaxCategory] += line.Tax(taxes);
        return byCategory;
    }
}
