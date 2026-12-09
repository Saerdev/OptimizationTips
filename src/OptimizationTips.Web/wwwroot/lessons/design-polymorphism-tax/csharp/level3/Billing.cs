// The billing run, one kind at a time:
//   1. Price: the kind's own formula, in a loop over its columns. One switch per kind, not per line.
//   2. Apply: the shared rules, driven by the kind's KindRules row (read once, before the loop).
// Each line's amount is computed once, and subtotal, discount, tax, revenue, commission, recognition
// and the tax return all happen in the same iteration. Neither loop makes a single call.

public static class Billing
{
    public static BillingResult Run(Ledger l)
    {
        int n = l.InvoiceCount;
        var totals = new long[n];
        var revenue = new long[Enum.GetValues<RevenueAccount>().Length];
        var taxByCategory = new long[Enum.GetValues<TaxCategory>().Length];
        long tax = 0, discounts = 0, commission = 0, recognized = 0;

        // Each invoice's tax rate per category, looked up once per invoice instead of once per line.
        int[] region = l.Region, standard = new int[n], reduced = new int[n], exempt = new int[n];
        for (int i = 0; i < n; i++)
        {
            standard[i] = l.TaxRates[region[i], (int)TaxCategory.Standard];
            reduced[i] = l.TaxRates[region[i], (int)TaxCategory.Reduced];
            exempt[i] = l.TaxRates[region[i], (int)TaxCategory.Exempt];
        }
        int[][] rateByCategory = [standard, reduced, exempt];

        var amounts = new long[l.Blocks.Max(b => b.Count)];
        foreach (var block in l.Blocks)
        {
            Price(block, amounts);

            // The kind's rules, hoisted out of the loop: inside it they're plain locals.
            KindRules rules = block.Rules;
            bool discountable = rules.Discountable, spread = rules.SpreadOverMonths;
            int commissionRate = rules.CommissionBasisPoints;
            int[] taxRate = rateByCategory[(int)rules.TaxCategory];
            int[] invoiceOf = block.Invoice, months = block.Extra, discountRate = l.DiscountBasisPoints;
            long blockTax = 0, blockDiscount = 0, blockNet = 0, blockCommission = 0, blockRecognized = 0;

            for (int i = 0; i < invoiceOf.Length; i++)
            {
                int invoice = invoiceOf[i];
                long amount = amounts[i];
                // Rules.Percent written out, so the loop makes no calls: (cents * bp + 5000) / 10000.
                long off = discountable ? (amount * discountRate[invoice] + 5_000) / 10_000 : 0;
                long net = amount - off;
                long lineTax = (net * taxRate[invoice] + 5_000) / 10_000;

                totals[invoice] += net + lineTax;       // subtotal - discount + tax
                blockDiscount += off;
                blockTax += lineTax;
                blockNet += net;
                blockCommission += (net * commissionRate + 5_000) / 10_000;
                blockRecognized += spread ? net / months[i] : net;
            }

            tax += blockTax;
            discounts += blockDiscount;
            commission += blockCommission;
            recognized += blockRecognized;
            revenue[(int)rules.Account] += blockNet;            // every line of a kind books to one account...
            taxByCategory[(int)rules.TaxCategory] += blockTax;  // ...and is taxed in one category
        }
        return new BillingResult(totals, revenue, taxByCategory, tax, discounts, commission, recognized);
    }

    // Each kind's price formula, as a tight loop over its columns: amounts[i] for line i.
    static void Price(LineBlock b, long[] amounts)
    {
        int count = b.Count;
        int[] q = b.Quantity, p = b.UnitPrice, x = b.Extra;
        switch (b.Kind)
        {
            case LineKind.Subscription: // seats * price per seat * months
                for (int i = 0; i < count; i++) amounts[i] = (long)q[i] * p[i] * x[i];
                break;
            case LineKind.Usage:        // included calls at the plan rate, the rest at the overage rate
                for (int i = 0; i < count; i++)
                {
                    long included = q[i] < Rules.UsageIncludedCalls ? q[i] : Rules.UsageIncludedCalls;
                    amounts[i] = (included * p[i] + (q[i] - included) * x[i]) / 1000;
                }
                break;
            case LineKind.OneTimeFee:
                for (int i = 0; i < count; i++) amounts[i] = p[i];
                break;
            case LineKind.SupportPlan:  // monthly base + incidents * per incident
                for (int i = 0; i < count; i++) amounts[i] = p[i] + (long)q[i] * x[i];
                break;
            case LineKind.Hardware:     // units * unit price + shipping
                for (int i = 0; i < count; i++) amounts[i] = (long)q[i] * p[i] + x[i];
                break;
            default:                    // a credit reduces the invoice
                for (int i = 0; i < count; i++) amounts[i] = -(long)p[i];
                break;
        }
    }
}
