public static class Solution
{
    // A currency code is three letters A-Z, so there are only 26 × 26 × 26 = 17,576 possible codes:
    // few enough to give every one of them a slot in a plain array.
    const int CodeCount = 26 * 26 * 26;

    public static ImportResult Import(string csv)
    {
        var payments = new int[CodeCount];
        var cents = new long[CodeCount];

        int rows = 0;
        ReadOnlySpan<char> rest = csv;
        NextLine(ref rest); // skip the header

        while (!rest.IsEmpty)
        {
            ReadOnlySpan<char> line = NextLine(ref rest);
            if (line.IsEmpty) continue;
            rows++;

            // orderId,customerId,currency,amount,status
            ReadOnlySpan<char> fields = line;
            NextField(ref fields);                                   // orderId: not needed
            NextField(ref fields);                                   // customerId: not needed
            int currency = CurrencySlot(NextField(ref fields), line);
            long amount = ParseCents(NextField(ref fields), line);
            ReadOnlySpan<char> status = NextField(ref fields);

            if (!status.SequenceEqual("settled")) continue;

            payments[currency]++;
            cents[currency] += amount;
        }

        // Turn the used slots back into currency codes. These are the only strings we create.
        var settled = new List<CurrencyTotal>();
        for (int slot = 0; slot < CodeCount; slot++)
        {
            if (payments[slot] == 0) continue;
            string code = string.Create(3, slot, static (chars, s) =>
            {
                chars[0] = (char)('A' + s / 676);
                chars[1] = (char)('A' + s / 26 % 26);
                chars[2] = (char)('A' + s % 26);
            });
            settled.Add(new CurrencyTotal(code, payments[slot], cents[slot]));
        }
        return new ImportResult(rows, settled);
    }

    // "EUR" read as a base-26 number: E = 4, U = 20, R = 17, so (4 × 26 + 20) × 26 + 17 = 3,241.
    static int CurrencySlot(ReadOnlySpan<char> code, ReadOnlySpan<char> line)
    {
        if (code.Length != 3) throw BadRow(line);
        int c0 = code[0] - 'A', c1 = code[1] - 'A', c2 = code[2] - 'A';
        if ((uint)c0 > 25 || (uint)c1 > 25 || (uint)c2 > 25) throw BadRow(line);
        return (c0 * 26 + c1) * 26 + c2;
    }

    // "1234.50" -> 123450. Digits, a '.', then exactly two digits; anything else is rejected.
    static long ParseCents(ReadOnlySpan<char> amount, ReadOnlySpan<char> line)
    {
        int dot = amount.Length - 3;
        if (dot < 1 || dot > 12 || amount[dot] != '.') throw BadRow(line);

        long whole = 0;
        for (int i = 0; i < dot; i++)
        {
            int digit = amount[i] - '0';
            if ((uint)digit > 9) throw BadRow(line);
            whole = whole * 10 + digit;
        }

        int tens = amount[dot + 1] - '0', ones = amount[dot + 2] - '0';
        if ((uint)tens > 9 || (uint)ones > 9) throw BadRow(line);
        return whole * 100 + tens * 10 + ones;
    }

    // Returns everything up to the next '\n' and moves `rest` past it.
    static ReadOnlySpan<char> NextLine(ref ReadOnlySpan<char> rest)
    {
        int end = rest.IndexOf('\n');
        if (end < 0) end = rest.Length;
        var line = rest.Slice(0, end);
        rest = end < rest.Length ? rest.Slice(end + 1) : default;
        return line;
    }

    // Returns everything up to the next ',' and moves `rest` past it.
    static ReadOnlySpan<char> NextField(ref ReadOnlySpan<char> rest)
    {
        int end = rest.IndexOf(',');
        if (end < 0) end = rest.Length;
        var field = rest.Slice(0, end);
        rest = end < rest.Length ? rest.Slice(end + 1) : default;
        return field;
    }

    // A hand-rolled parser must still refuse bad input instead of guessing.
    static FormatException BadRow(ReadOnlySpan<char> line) =>
        new($"Malformed payment row: '{line}'");
}
