// The harness builds the test data and calls your Solution. It's identical for every level,
// so the timings compare like with like. Setup is not timed; Execute is.

// One incident window: count errors with From <= timestamp < To.
public sealed record Input(string[] Lines, DateTimeOffset From, DateTimeOffset To);

public static class Harness
{
    static readonly string[] Services =
    [
        "PaymentService", "OrderService", "InventoryService", "AuthService",
        "NotificationService", "ShippingService", "SearchService", "CartService",
    ];

    static readonly string[] InfoMessages =
    [
        "Request completed in {0} ms", "Cache hit for key product:{0}", "User {0} signed in",
        "Health check OK", "Processed batch of {0} events", "Connection pool size is {0}",
    ];

    static readonly string[] ErrorMessages =
    [
        "Timeout calling bank API (attempt {0})", "NullReferenceException in handler #{0}",
        "Database deadlock, transaction {0} rolled back", "Upstream returned HTTP 503 after {0} ms",
    ];

    // size = number of log lines (about 1 second apart). The window covers the middle half.
    public static Input Setup(int size)
    {
        var random = new Random(42);
        var start = new DateTimeOffset(2024, 3, 15, 0, 0, 0, TimeSpan.Zero);
        var time = start;

        var lines = new List<string>(size);
        while (lines.Count < size)
        {
            time = time.AddMilliseconds(random.Next(0, 2_000));
            string timestamp = time.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
            string service = Services[random.Next(Services.Length)];

            int roll = random.Next(100);
            string level = roll < 5 ? "ERROR" : roll < 15 ? "WARN" : roll < 75 ? "INFO" : "DEBUG";
            string[] messages = level == "ERROR" ? ErrorMessages : InfoMessages;
            string message = string.Format(CultureInfo.InvariantCulture,
                messages[random.Next(messages.Length)], random.Next(1, 5_000));

            lines.Add($"{timestamp} {level} [{service}] {message}");

            // Some errors are followed by a stack trace, which doesn't look like a log line at all.
            if (level == "ERROR" && random.Next(3) == 0)
            {
                lines.Add($"   at {service}.Handlers.ProcessAsync(Request request)");
                lines.Add($"   at {service}.Pipeline.RunAsync()");
            }
        }

        return new Input(lines.Take(size).ToArray(), start.AddSeconds(size / 4.0), start.AddSeconds(size * 3 / 4.0));
    }

    public static Dictionary<string, int> Execute(Input input) =>
        Solution.CountErrorsByService(input.Lines, input.From, input.To);

    public static string Describe(Dictionary<string, int> errorsByService)
    {
        var sorted = errorsByService.OrderBy(pair => pair.Key, StringComparer.Ordinal).ToList();
        return $"{errorsByService.Values.Sum()} errors in {sorted.Count} services: " +
               string.Join(", ", sorted.Select(pair => $"{pair.Key}={pair.Value}"));
    }
}
