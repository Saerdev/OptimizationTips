public static class Solution
{
    const int CodeCount = 26 * 26 * 26; // one slot per possible currency code, as in level 3

    public static ImportResult Import(string csv)
    {
        var payments = new int[CodeCount];
        var cents = new long[CodeCount];

        int rows = 0;
        ReadOnlySpan<char> text = csv;
        int p = text.IndexOf('\n') + 1; // skip the header; from here on `p` only moves forward

        while (p < text.Length)
        {
            if (text[p] == '\n') { p++; continue; } // empty line
            int lineStart = p;
            rows++;

            // orderId,customerId: walk past two commas, but never past the end of the line.
            for (int commas = 0; commas < 2; p++)
            {
                if (p >= text.Length || text[p] == '\n') throw BadRow(text, lineStart);
                if (text[p] == ',') commas++;
            }

            // Currency: three letters A-Z and a comma, straight into a slot number.
            if (p + 4 > text.Length || text[p + 3] != ',') throw BadRow(text, lineStart);
            int c0 = text[p] - 'A', c1 = text[p + 1] - 'A', c2 = text[p + 2] - 'A';
            if ((uint)c0 > 25 || (uint)c1 > 25 || (uint)c2 > 25) throw BadRow(text, lineStart);
            int currency = (c0 * 26 + c1) * 26 + c2;
            p += 4;

            // Amount: digits, '.', two digits, ','. Accumulate whole cents as we read.
            long amount = 0;
            int digitsStart = p;
            while (p < text.Length && (uint)(text[p] - '0') <= 9)
                amount = amount * 10 + (text[p++] - '0');
            if (p == digitsStart || p - digitsStart > 12 || p + 4 > text.Length || text[p] != '.' || text[p + 3] != ',')
                throw BadRow(text, lineStart);
            int d1 = text[p + 1] - '0', d2 = text[p + 2] - '0';
            if ((uint)d1 > 9 || (uint)d2 > 9) throw BadRow(text, lineStart);
            amount = amount * 100 + d1 * 10 + d2;
            p += 4;

            // Status: the common case is "settled\n", and then we already know where the next line starts.
            if (text.Slice(p).StartsWith("settled\n") || text.Slice(p).SequenceEqual("settled"))
            {
                payments[currency]++;
                cents[currency] += amount;
                p += 8;
            }
            else
            {
                while (p < text.Length && text[p] != '\n') p++;
                p++;
            }
        }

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

    // Only called when something is wrong, so it can afford to find the end of the line.
    static FormatException BadRow(ReadOnlySpan<char> text, int lineStart)
    {
        var line = text.Slice(lineStart);
        int end = line.IndexOf('\n');
        return new($"Malformed payment row: '{(end < 0 ? line : line.Slice(0, end))}'");
    }
}
