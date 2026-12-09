public static class Solution
{
    // 64 KB of the file are read at a time, whatever the size of the file.
    const int BufferSize = 64 * 1024;

    // The running totals for one meter. There are only a handful of meters, so each one gets a small
    // number (its index in the list) the first time it appears, and keeps its name as the file's bytes.
    sealed class Running
    {
        public byte[] Name;
        public ulong Packed; // the name's bytes packed into one number (the first 8, for a longer name)
        public int Lines;
        public long Quantity;
    }

    public static UsageSummary Summarize(Stream file)
    {
        var meters = new List<Running>();
        // Meter index + 1 by (name length, first byte), 0 if not seen yet: one array read finds the meter.
        var byShape = new int[32 * 256];
        int count = 0;
        bool header = true;

        var buffer = new byte[BufferSize];
        int filled = 0; // bytes in the buffer; an unfinished last line waits here for the next read

        while (true)
        {
            int read = file.Read(buffer, filled, buffer.Length - filled);
            filled += read;

            // Every complete line in the buffer, found by its '\n' and parsed where it lies: no strings.
            int start = 0;
            int newline;
            while ((newline = buffer.AsSpan(start, filled - start).IndexOf((byte)'\n')) >= 0)
            {
                int end = start + newline;
                if (header) header = false;
                else if (end > start) { Add(buffer, start, end, meters, byShape); count++; }
                start = end + 1;
            }

            if (read == 0)
            {
                // End of file: a last line without '\n' is still a line.
                if (start < filled && !header) { Add(buffer, start, filled, meters, byShape); count++; }
                break;
            }

            // Move the unfinished line to the front, and fill the rest of the buffer on the next read.
            buffer.AsSpan(start, filled - start).CopyTo(buffer);
            filled -= start;
            if (filled == buffer.Length) throw new FormatException("A line is longer than the read buffer.");
        }

        // The only strings: one per meter, decoded from its bytes at the very end.
        var totals = meters.Select(m => new MeterTotal(Encoding.UTF8.GetString(m.Name), m.Lines, m.Quantity)).ToList();
        return new UsageSummary(count, totals);
    }

    // The line is buffer[start..end), without its '\n'.
    // timestamp,account,meter,region,quantity: both fields we need are near the end, so read backwards.
    static void Add(byte[] buffer, int start, int end, List<Running> meters, int[] byShape)
    {
        // Quantity: the digits after the last comma, accumulated right to left.
        long quantity = 0, scale = 1;
        int p = end - 1;
        for (; p >= start && (uint)(buffer[p] - '0') <= 9; p--, scale *= 10)
            quantity += (buffer[p] - '0') * scale;
        if (p == end - 1 || p < start || buffer[p] != ',' || end - 1 - p > 15) throw Malformed(buffer, start, end);

        // Skip the region back to its comma.
        p--;
        while (p >= start && buffer[p] != ',') p--;
        int regionComma = p;

        // The meter: the bytes back to the next comma, packed into one number on the way.
        ulong packed = 0;
        for (p--; p >= start && buffer[p] != ','; p--)
            packed = packed << 8 | buffer[p];
        if (p < start) throw Malformed(buffer, start, end);
        int length = regionComma - p - 1;

        // Which meter? (length, first byte) gives a candidate, and the packed bytes confirm it.
        int shape = length is > 0 and < 32 ? length << 8 | buffer[p + 1] : 0;
        int index = byShape[shape] - 1;
        if (index < 0 || meters[index].Packed != packed || (length > 8 && !buffer.AsSpan(p + 1, length).SequenceEqual(meters[index].Name)))
            byShape[shape] = (index = Find(buffer.AsSpan(p + 1, length), packed, meters)) + 1;

        var running = meters[index];
        running.Lines++;
        running.Quantity += quantity;
    }

    // The slow path: a meter we haven't seen yet, or two meters with the same length and first letter.
    static int Find(ReadOnlySpan<byte> name, ulong packed, List<Running> meters)
    {
        for (int i = 0; i < meters.Count; i++)
            if (name.SequenceEqual(meters[i].Name)) return i;
        meters.Add(new Running { Name = name.ToArray(), Packed = packed });
        return meters.Count - 1;
    }

    static FormatException Malformed(byte[] buffer, int start, int end) =>
        new($"Malformed usage line: '{Encoding.UTF8.GetString(buffer, start, end - start)}'");
}
