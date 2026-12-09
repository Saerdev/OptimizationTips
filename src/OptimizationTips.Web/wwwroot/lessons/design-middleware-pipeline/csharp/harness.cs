// The harness builds a recorded stream of HTTP requests and replays it through your server, in
// process. It's identical for every level, so the timings compare like with like.
// Setup is not timed; Execute is (including the server's startup, which happens once per run).

// One incoming request, as the web server hands it to the application.
public sealed class Request
{
    public string Method { get; init; }
    public string Path { get; init; }
    public Dictionary<string, string> Headers { get; init; }
    public long TimestampMs { get; init; }   // when it arrived, in ms since the recording started
}

public sealed record Product(int Id, string Name, int PriceCents);

// Role is "customer", "member" (10% off everything) or "admin".
public sealed record User(int Id, string Name, string Role);

public sealed record Input(List<Product> Products, Dictionary<string, User> Tokens, List<Request> Requests);

// What the replay produced: how many responses of each status, the number of tracing spans,
// and a checksum over every response (status, value and headers, in order).
public sealed class Report
{
    readonly int[] byStatus = new int[600];
    public int Requests { get; private set; }
    public long Checksum { get; private set; }
    public long Spans { get; set; }

    public void Record(int status, long value, int headerCount)
    {
        byStatus[status]++;
        Requests++;
        Checksum = Checksum * 31 + status * 1_000_003L + value * 7 + headerCount;
    }

    public int Count(int status) => byStatus[status];
}

public static class Harness
{
    // size = number of requests in the recording (about a minute of traffic for one instance).
    public static Input Setup(int size)
    {
        var random = new Random(42);

        // 2,000 product ids, about 10% of them discontinued (404).
        var products = new List<Product>();
        for (int id = 1; id <= 2000; id++)
            if (random.Next(10) != 0)
                products.Add(new Product(id, $"Product {id}", random.Next(199, 49_999)));

        // 500 users with an access token each; a few are admins, a fifth are members.
        var users = new List<(string Token, User User)>();
        var tokens = new Dictionary<string, User>();
        for (int i = 0; i < 500; i++)
        {
            string role = i < 5 ? "admin" : random.Next(5) == 0 ? "member" : "customer";
            string token = $"tok-{random.Next():x8}{random.Next():x8}";
            var user = new User(i + 1, $"User {i + 1}", role);
            users.Add((token, user));
            tokens[token] = user;
        }

        string[] agents = ["Mozilla/5.0 (Windows NT 10.0)", "Mozilla/5.0 (iPhone)", "okhttp/4.12", "curl/8.5"];
        var requests = new List<Request>(size);
        long now = 0;
        for (int i = 0; i < size; i++)
        {
            now += random.Next(3); // roughly 1,000 requests a second

            var headers = new Dictionary<string, string>
            {
                ["Accept"] = "application/json",
                ["User-Agent"] = agents[random.Next(agents.Length)],
            };

            // Browsers on the shop's sites send an Origin (CORS); so do a few sites that aren't allowed.
            int origin = random.Next(100);
            if (origin < 20) headers["Origin"] = "https://shop.example.com";
            else if (origin < 27) headers["Origin"] = "https://m.shop.example.com";
            else if (origin < 30) headers["Origin"] = "https://coupons.example.net";

            // A few busy clients send most of the traffic, so some of them hit the rate limit.
            var (token, user) = users[(int)(users.Count * Math.Pow(random.NextDouble(), 3))];
            int auth = random.Next(100);
            if (auth < 65) headers["Authorization"] = "Bearer " + token;
            else if (auth < 68) headers["Authorization"] = "Bearer tok-expired" + random.Next(1000);

            int productId = random.Next(1, 2001);
            int roll = random.Next(100);
            (string method, string path) =
                roll < 10 ? ("GET", "/health") :
                roll < 55 ? ("GET", $"/products/{productId}") :
                roll < 72 ? ("POST", $"/cart/items/{productId}") :
                roll < 90 ? ("GET", "/cart") :
                roll < 93 ? ("GET", "/admin/stats") :
                roll < 95 ? ("GET", $"/products/{productId}x") :     // a client bug: 400
                roll < 97 ? ("DELETE", $"/products/{productId}") :    // no such route: 404
                            ("GET", "/favicon.ico");                  // 404

            requests.Add(new Request { Method = method, Path = path, Headers = headers, TimestampMs = now });
        }

        return new Input(products, tokens, requests);
    }

    public static Report Execute(Input input) => Server.Run(input);

    public static string Describe(Report r) =>
        $"{r.Requests} requests: 200 x{r.Count(200)}, 201 x{r.Count(201)}, 400 x{r.Count(400)}, " +
        $"401 x{r.Count(401)}, 403 x{r.Count(403)}, 404 x{r.Count(404)}, 429 x{r.Count(429)}, " +
        $"500 x{r.Count(500)}, {r.Spans} spans, checksum {r.Checksum}";
}
