public static class Solution
{
    // Where a field sits in the export. The report copies the characters from there, so the field
    // never becomes a string of its own.
    public readonly record struct Field(int Start, int Length);

    // An order line that points into the export instead of copying out of it: no strings, money as
    // a whole number of cents instead of a decimal, and a struct, so a List of them is one array
    // instead of one object per line.
    public readonly record struct OrderLine(
        Field Invoice, int CustomerNumber, Field Date, Field Sku, int Quantity, int UnitCents);

    // What the report needs from a customer, worked out once per customer instead of once per line.
    public sealed record Account(string NameAndCountry, string DiscountColumn, int DiscountPercent);

    public static InvoiceReport BuildReport(InvoiceInput input)
    {
        string export = input.OrderExport;
        var clock = Stopwatch.StartNew();

        // 1. Parse: CSV text -> order lines that point into the text.
        List<OrderLine> orders = ParseOrders(export);
        double parseMs = clock.Elapsed.TotalMilliseconds;
        clock.Restart();

        // 2. Match: one hash lookup per order line (level 3), keyed by the number in "CUST-104233".
        // The customer's columns of the report are formatted here, once per customer.
        var accounts = new Dictionary<int, Account>(input.Customers.Count);
        foreach (var customer in input.Customers)
        {
            decimal percent = customer.DiscountRate * 100;
            if (percent != decimal.Truncate(percent))
                throw new NotSupportedException($"{customer.Code}: discounts are whole percentages");
            accounts[CustomerNumber(customer.Code)] = new Account(
                customer.Name.PadRight(30) + customer.Country.PadRight(4),
                $" -{(int)percent,3}%",
                (int)percent);
        }

        var accountOf = new Account[orders.Count]; // stays null for a closed account
        int unmatched = 0;
        for (int i = 0; i < orders.Count; i++)
        {
            if (!accounts.TryGetValue(orders[i].CustomerNumber, out accountOf[i]))
                unmatched++; // a closed account: finance follows these up by hand
        }
        double matchMs = clock.Elapsed.TotalMilliseconds;
        clock.Restart();

        // 3. Format: integer math on cents, and the numbers written digit by digit, into a builder
        // sized for the whole report up front: a line is 111 characters with its newline, and a
        // little room to spare means the builder never has to grow.
        var text = new StringBuilder(orders.Count * 112);
        long grandTotalCents = 0;
        for (int i = 0; i < orders.Count; i++)
        {
            Account account = accountOf[i];
            if (account == null)
                continue;
            OrderLine order = orders[i];
            long net = NetCents(order.Quantity, order.UnitCents, account.DiscountPercent);
            grandTotalCents += net;
            if (text.Length > 0)
                text.Append('\n');
            AppendLeft(text, export.AsSpan(order.Invoice.Start, order.Invoice.Length), 18);
            text.Append(export.AsSpan(order.Date.Start, order.Date.Length)).Append("  ");
            text.Append(account.NameAndCountry);
            AppendLeft(text, export.AsSpan(order.Sku.Start, order.Sku.Length), 11);
            AppendNumber(text, order.Quantity, 5);
            text.Append(" x ");
            AppendMoney(text, order.UnitCents, 9);
            text.Append(account.DiscountColumn);
            AppendMoney(text, net, 12);
        }
        double formatMs = clock.Elapsed.TotalMilliseconds;

        Console.WriteLine($"parse  {parseMs,8:F1} ms");
        Console.WriteLine($"match  {matchMs,8:F1} ms");
        Console.WriteLine($"format {formatMs,8:F1} ms");

        return new InvoiceReport(text.ToString(), orders.Count - unmatched, unmatched, grandTotalCents / 100m);
    }

    // quantity × price × (100 - discount)% in cents, rounded the way Math.Round rounds a decimal:
    // to the nearest cent, and exactly half a cent to the even neighbour ("banker's rounding").
    static long NetCents(int quantity, int unitCents, int discountPercent)
    {
        long hundredths = (long)quantity * unitCents * (100 - discountPercent); // in 1/100 of a cent
        long cents = hundredths / 100;
        long rest = hundredths % 100;
        if (rest > 50 || (rest == 50 && cents % 2 == 1))
            cents++;
        return cents;
    }

    static void AppendLeft(StringBuilder text, ReadOnlySpan<char> value, int width)
    {
        text.Append(value);
        if (value.Length < width)
            text.Append(' ', width - value.Length);
    }

    static void AppendRight(StringBuilder text, ReadOnlySpan<char> value, int width)
    {
        if (value.Length < width)
            text.Append(' ', width - value.Length);
        text.Append(value);
    }

    // The digits of `value`, right-aligned in `width` characters, like {value,5}.
    static void AppendNumber(StringBuilder text, int value, int width)
    {
        Span<char> digits = stackalloc char[12];
        int start = digits.Length;
        do
        {
            digits[--start] = (char)('0' + value % 10);
            value /= 10;
        } while (value > 0);
        AppendRight(text, digits[start..], width);
    }

    // Cents as "12,345.67", right-aligned in `width` characters, like {value,12:N2}.
    static void AppendMoney(StringBuilder text, long cents, int width)
    {
        Span<char> digits = stackalloc char[32];
        int start = digits.Length;
        digits[--start] = (char)('0' + cents % 10);
        digits[--start] = (char)('0' + cents / 10 % 10);
        digits[--start] = '.';
        long whole = cents / 100;
        int count = 0;
        do
        {
            if (count > 0 && count % 3 == 0)
                digits[--start] = ',';
            digits[--start] = (char)('0' + whole % 10);
            whole /= 10;
            count++;
        } while (whole > 0);
        AppendRight(text, digits[start..], width);
    }

    // Walk the export once, as in level 2, but remember where each text field is instead of copying
    // it into a new string. The numbers are parsed straight from the text. A row with a missing
    // field puts a newline or comma into the quantity or price, which int.Parse rejects, so a broken
    // export still fails the job.
    static List<OrderLine> ParseOrders(string export)
    {
        var orders = new List<OrderLine>(export.Length / 56); // rows are about 57 characters
        int at = export.IndexOf('\n') + 1; // skip the header

        while (at < export.Length)
        {
            if (export[at] == '\n')
            {
                at++; // an empty row
                continue;
            }
            Field invoice = NextField(export, ref at, ',');
            Field customer = NextField(export, ref at, ',');
            Field date = NextField(export, ref at, ',');
            Field sku = NextField(export, ref at, ',');
            Field quantity = NextField(export, ref at, ',');
            Field price = NextField(export, ref at, '\n');
            orders.Add(new OrderLine(
                invoice,
                CustomerNumber(export.AsSpan(customer.Start, customer.Length)),
                date,
                sku,
                int.Parse(export.AsSpan(quantity.Start, quantity.Length), NumberStyles.None, CultureInfo.InvariantCulture),
                ParseCents(export.AsSpan(price.Start, price.Length))));
        }
        return orders;
    }

    // Finds the text from `at` up to the next separator (or the end) and moves `at` past it.
    static Field NextField(string export, ref int at, char separator)
    {
        int end = export.IndexOf(separator, at);
        if (end < 0)
            end = export.Length;
        var field = new Field(at, end - at);
        at = end + 1;
        return field;
    }

    // "CUST-104233" -> 104233
    static int CustomerNumber(ReadOnlySpan<char> code)
    {
        if (!code.StartsWith("CUST-"))
            throw new FormatException($"Not a customer code: {code}");
        return int.Parse(code[5..], NumberStyles.None, CultureInfo.InvariantCulture);
    }

    // "19.99" -> 1999. The export always has two decimals; anything else is a broken row.
    static int ParseCents(ReadOnlySpan<char> price)
    {
        int dot = price.IndexOf('.');
        if (dot < 0 || price.Length - dot != 3)
            throw new FormatException($"Not a price: {price}");
        return int.Parse(price[..dot], NumberStyles.None, CultureInfo.InvariantCulture) * 100
             + int.Parse(price[(dot + 1)..], NumberStyles.None, CultureInfo.InvariantCulture);
    }
}
