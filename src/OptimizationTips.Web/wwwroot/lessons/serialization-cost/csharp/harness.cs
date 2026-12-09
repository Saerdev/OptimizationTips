// The harness builds the test data and calls your Solution. It's identical for every level,
// so the timings compare like with like. Setup is not timed; Execute is.

public sealed class OrderLine
{
    public string Sku { get; set; }
    public string Description { get; set; }
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
}

public enum OrderStatus { Pending, Paid, Shipped, Delivered, Cancelled }

public sealed class Order
{
    public int Id { get; set; }
    public string CustomerName { get; set; }
    public DateTime CreatedAt { get; set; }
    public OrderStatus Status { get; set; }
    public decimal Total { get; set; }
    public List<OrderLine> Lines { get; set; }
}

// The body of one HTTP response. Like the real one it only accepts bytes. The harness reuses it
// for every request and checksums what was written, to prove every level sends the same bytes.
public sealed class ResponseBody : Stream
{
    byte[] data = new byte[64 * 1024];
    int length;

    public int Bytes => length;

    public void Clear() => length = 0;

    public override void Write(ReadOnlySpan<byte> buffer)
    {
        if (length + buffer.Length > data.Length)
            Array.Resize(ref data, Math.Max(data.Length * 2, length + buffer.Length));
        buffer.CopyTo(data.AsSpan(length));
        length += buffer.Length;
    }

    // A fast, order-sensitive checksum of the bytes written since Clear().
    public ulong Checksum()
    {
        var bytes = data.AsSpan(0, length);
        var words = MemoryMarshal.Cast<byte, ulong>(bytes);
        ulong h = 14695981039346656037;
        foreach (ulong w in words) h = (h ^ w) * 1099511628211;
        foreach (byte b in bytes.Slice(words.Length * 8)) h = (h ^ b) * 1099511628211;
        return h ^ (ulong)length;
    }

    public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));
    public override bool CanRead => false;
    public override bool CanSeek => false;
    public override bool CanWrite => true;
    public override long Length => length;
    public override long Position { get => length; set => throw new NotSupportedException(); }
    public override void Flush() { }
    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
}

public sealed record Input(List<List<Order>> Pages, int Requests);

public sealed record Traffic(int Responses, long Bytes, ulong Checksum);

public static class Harness
{
    public const int PageSize = 25;


    static readonly string[] FirstNames = ["Ada", "Grace", "Linus", "Margaret", "Ken", "Barbara", "Dennis", "Frances", "Alan", "Radia"];
    static readonly string[] LastNames = ["Lovelace", "Hopper", "Torvalds", "Hamilton", "Thompson", "Liskov", "Ritchie", "Allen", "Turing", "Perlman"];
    static readonly string[] Products = ["USB-C cable 2 m", "Wireless mouse", "Laptop stand", "Mechanical keyboard", "27-inch monitor", "Webcam HD", "Desk lamp", "Noise-cancelling headphones"];

    // size = number of GET /orders?page=N requests. Each response is one page of 25 orders as a
    // camelCase JSON array; the requests cycle through 40 pages of recent orders.
    public static Input Setup(int size)
    {
        var random = new Random(42);
        var pages = new List<List<Order>>();
        var created = new DateTime(2024, 3, 1, 8, 0, 0, DateTimeKind.Utc);
        int id = 100_001;

        for (int p = 0; p < 40; p++)
        {
            var page = new List<Order>(PageSize);
            for (int i = 0; i < PageSize; i++)
            {
                created = created.AddSeconds(random.Next(5, 600));
                var lines = new List<OrderLine>();
                int lineCount = random.Next(1, 6);
                for (int l = 0; l < lineCount; l++)
                {
                    int product = random.Next(Products.Length);
                    lines.Add(new OrderLine
                    {
                        Sku = $"SKU-{product + 1:D3}-{random.Next(10):D1}",
                        Description = Products[product],
                        Quantity = random.Next(1, 4),
                        UnitPrice = random.Next(299, 49_999) / 100m,
                    });
                }

                page.Add(new Order
                {
                    Id = id++,
                    CustomerName = $"{FirstNames[random.Next(FirstNames.Length)]} {LastNames[random.Next(LastNames.Length)]}",
                    CreatedAt = created,
                    Status = (OrderStatus)random.Next(5),
                    Total = lines.Sum(l => l.Quantity * l.UnitPrice),
                    Lines = lines,
                });
            }
            pages.Add(page);
        }

        return new Input(pages, size);
    }

    public static Traffic Execute(Input input)
    {
        var body = new ResponseBody();
        long bytes = 0;
        ulong checksum = 0;
        for (int r = 0; r < input.Requests; r++)
        {
            body.Clear();
            Solution.WriteOrdersPage(input.Pages[r % input.Pages.Count], body);
            bytes += body.Bytes;
            checksum = checksum * 31 + body.Checksum();
        }
        return new Traffic(input.Requests, bytes, checksum);
    }

    public static string Describe(Traffic traffic) =>
        $"{traffic.Responses} responses, {traffic.Bytes} bytes, checksum {traffic.Checksum:x16}";
}
