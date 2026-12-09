// The month-end billing run: seven steps, each one a small calculator that only talks to LineItem.
// None of them knows which kinds of line exist.

public static class Billing
{
    public static BillingResult Run(Ledger ledger)
    {
        foreach (var invoice in ledger.Invoices)
            invoice.ResetTotals();

        AddSubtotals(ledger.Lines);
        ApplyDiscounts(ledger.Lines);
        ApplyTax(ledger.Lines, ledger.Taxes);
        long[] revenue = AllocateRevenue(ledger.Lines);
        long commission = ComputeCommission(ledger.Lines);
        long recognized = RecognizeRevenue(ledger.Lines);
        long[] taxByCategory = FileTaxReturn(ledger.Lines, ledger.Taxes);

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

    static void AddSubtotals(List<LineItem> lines)
    {
        foreach (var line in lines)
            line.Invoice.Subtotal += line.Amount();
    }

    // The customer's contract discount, on the lines that allow it.
    static void ApplyDiscounts(List<LineItem> lines)
    {
        foreach (var line in lines)
            line.Invoice.Discount += line.Discount();
    }

    // Tax per line, on the discounted amount, at the rate for the invoice's region.
    static void ApplyTax(List<LineItem> lines, TaxTable taxes)
    {
        foreach (var line in lines)
            line.Invoice.Tax += line.Tax(taxes);
    }

    // Finance books the net revenue (after discount, before tax) per account.
    static long[] AllocateRevenue(List<LineItem> lines)
    {
        var revenue = new long[Enum.GetValues<RevenueAccount>().Length];
        foreach (var line in lines)
            revenue[(int)line.Account] += line.NetAmount();
        return revenue;
    }

    // Sales commission, a percentage of net revenue that depends on the kind of charge.
    static long ComputeCommission(List<LineItem> lines)
    {
        long total = 0;
        foreach (var line in lines)
            total += line.Commission();
        return total;
    }

    // Revenue the books recognize this month (prepaid subscriptions are spread over their months).
    static long RecognizeRevenue(List<LineItem> lines)
    {
        long total = 0;
        foreach (var line in lines)
            total += line.RecognizedNow();
        return total;
    }

    // The tax return: tax owed per tax category (the tax team's report, so its own calculator).
    static long[] FileTaxReturn(List<LineItem> lines, TaxTable taxes)
    {
        var byCategory = new long[Enum.GetValues<TaxCategory>().Length];
        foreach (var line in lines)
            byCategory[(int)line.TaxCategory] += line.Tax(taxes);
        return byCategory;
    }
}
