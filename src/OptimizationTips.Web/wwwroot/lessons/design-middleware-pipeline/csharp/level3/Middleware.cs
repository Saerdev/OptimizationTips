// The application: its settings, services, middleware and endpoints, and how they're wired together.
// Everything is a singleton now: the container builds the whole object graph once, at startup.
// Settings are bound once (IOptions), and whatever a middleware can work out from them it works
// out in its constructor. The per-request state (the user, the route value) travels on the HttpContext.

public static class Startup
{
    // appsettings.json, already loaded.
    static readonly Dictionary<string, string> Settings = new()
    {
        ["Cors:AllowedOrigins"] = "https://shop.example.com;https://m.shop.example.com",
        ["RateLimit:PermitLimit"] = "5",
        ["RateLimit:WindowMs"] = "1000",
        ["Pricing:MemberDiscountPercent"] = "10",
        ["Caching:PublicMaxAgeSeconds"] = "60",
    };

    public static void ConfigureServices(ServiceContainer services, Input input)
    {
        services.AddSingleton(new Configuration(Settings));
        services.AddSingleton<ICatalog>(new Catalog(input.Products));
        services.AddSingleton<ITokenStore>(new TokenStore(input.Tokens));
        services.AddSingleton<ICartStore, CartStore>();
        services.AddSingleton<IRateLimiter, FixedWindowRateLimiter>();
        services.AddSingleton<IMetrics, Metrics>();
        services.AddSingleton<ITracer, Tracer>();
        services.AddSingleton<ILogger, MemoryLogger>();

        // Bound once at startup. A settings change now needs a restart (or a reload hook).
        services.AddSingleton<IOptions<CorsOptions>, Options<CorsOptions>>();
        services.AddSingleton<IOptions<RateLimitOptions>, Options<RateLimitOptions>>();
        services.AddSingleton<IOptions<PricingOptions>, Options<PricingOptions>>();
        services.AddSingleton<IOptions<CachingOptions>, Options<CachingOptions>>();

        services.AddSingleton<PricingService>();
        services.AddSingleton<ProductsController>();
        services.AddSingleton<CartController>();
        services.AddSingleton<AdminController>();

        // The endpoints are bound to their controllers once: each handler is a ready-made delegate.
        services.AddSingleton(Routes(services.CreateScope()));

        services.AddSingleton<ErrorHandlingMiddleware>();
        services.AddSingleton<MetricsMiddleware>();
        services.AddSingleton<SecurityHeadersMiddleware>();
        services.AddSingleton<CorsMiddleware>();
        services.AddSingleton<AuthenticationMiddleware>();
        services.AddSingleton<RoutingMiddleware>();
        services.AddSingleton<AuthorizationMiddleware>();
        services.AddSingleton<RateLimitingMiddleware>();
        services.AddSingleton<CachingMiddleware>();
        services.AddSingleton<EndpointMiddleware>();
    }

    public static PipelineBuilder ConfigurePipeline(PipelineBuilder app) => app
        .Use<ErrorHandlingMiddleware>()
        .Use<MetricsMiddleware>()
        .Use<SecurityHeadersMiddleware>()
        .Use<CorsMiddleware>()
        .Use<AuthenticationMiddleware>()
        .Use<RoutingMiddleware>()
        .Use<AuthorizationMiddleware>()
        .Use<RateLimitingMiddleware>()
        .Use<CachingMiddleware>()
        .Use<EndpointMiddleware>();

    static RouteTable Routes(Scope services)
    {
        var products = services.Get<ProductsController>();
        var cart = services.Get<CartController>();
        var admin = services.Get<AdminController>();
        return new RouteTable()
            .Map("GET", "/health", null, context => context.Response.Write(200, 1))
            .Map("GET", "/products/{id}", null, products.Get)
            .Map("GET", "/cart", "user", cart.Get)
            .Map("POST", "/cart/items/{id}", "user", cart.Add)
            .Map("GET", "/admin/stats", "admin", admin.Stats);
    }
}

public sealed class CorsOptions { public string AllowedOrigins { get; set; } = ""; }
public sealed class RateLimitOptions { public int PermitLimit { get; set; } public long WindowMs { get; set; } }
public sealed class PricingOptions { public int MemberDiscountPercent { get; set; } }
public sealed class CachingOptions { public int PublicMaxAgeSeconds { get; set; } }

// ---------------------------------------------------------------- middleware

public sealed class ErrorHandlingMiddleware(ILogger logger) : IMiddleware
{
    public void Invoke(HttpContext context, RequestDelegate next)
    {
        try { next(context); }
        catch (Exception e)
        {
            logger.Error($"{context.Request.Method} {context.Request.Path} failed: {e.Message}");
            context.Response.Write(500, 0);
        }
    }
}

public sealed class MetricsMiddleware(IMetrics metrics) : IMiddleware
{
    public void Invoke(HttpContext context, RequestDelegate next)
    {
        next(context);
        metrics.CountResponse(context.Response.StatusCode);
    }
}

public sealed class SecurityHeadersMiddleware : IMiddleware
{
    public void Invoke(HttpContext context, RequestDelegate next)
    {
        context.Response.Headers["X-Content-Type-Options"] = "nosniff";
        context.Response.Headers["X-Frame-Options"] = "DENY";
        next(context);
    }
}

// Lets the shop's own web apps call the API from the browser.
public sealed class CorsMiddleware(IOptions<CorsOptions> options) : IMiddleware
{
    readonly HashSet<string> allowedOrigins = [.. options.Value.AllowedOrigins.Split(';')];

    public void Invoke(HttpContext context, RequestDelegate next)
    {
        if (context.Request.Headers.TryGetValue("Origin", out var origin) && allowedOrigins.Contains(origin))
        {
            context.Response.Headers["Access-Control-Allow-Origin"] = origin;
            context.Response.Headers["Vary"] = "Origin";
        }
        next(context);
    }
}

// Reads "Authorization: Bearer <token>" and signs the user in for the rest of the request.
public sealed class AuthenticationMiddleware(ITokenStore tokens) : IMiddleware
{
    public void Invoke(HttpContext context, RequestDelegate next)
    {
        if (context.Request.Headers.TryGetValue("Authorization", out var header) &&
            header.StartsWith("Bearer ", StringComparison.Ordinal))
        {
            context.User = tokens.FindByToken(header.AsSpan("Bearer ".Length));
        }
        next(context);
    }
}

public sealed class RoutingMiddleware(RouteTable routes) : IMiddleware
{
    public void Invoke(HttpContext context, RequestDelegate next)
    {
        context.Endpoint = routes.Match(context);
        if (context.Endpoint == null) { context.Response.Write(404, 0); return; }
        next(context);
    }
}

public sealed class AuthorizationMiddleware : IMiddleware
{
    public void Invoke(HttpContext context, RequestDelegate next)
    {
        var policy = context.Endpoint.Policy;
        if (policy != null)
        {
            if (context.User == null) { context.Response.Write(401, 0); return; }
            if (policy != "user" && context.User.Role != policy) { context.Response.Write(403, 0); return; }
        }
        next(context);
    }
}

// Each signed-in user may make PermitLimit changes (POSTs) per window.
public sealed class RateLimitingMiddleware(IRateLimiter limiter, IOptions<RateLimitOptions> options) : IMiddleware
{
    readonly int permitLimit = options.Value.PermitLimit;
    readonly long windowMs = options.Value.WindowMs;

    public void Invoke(HttpContext context, RequestDelegate next)
    {
        if (context.Request.Method == "POST" && context.User != null &&
            !limiter.TryAcquire(context.User.Id, context.Request.TimestampMs, permitLimit, windowMs))
        {
            context.Response.Write(429, 0);
            return;
        }
        next(context);
    }
}

// Successful anonymous GETs can be cached by the CDN; anything personal must not be.
public sealed class CachingMiddleware(IOptions<CachingOptions> options) : IMiddleware
{
    readonly string publicCacheControl = $"public, max-age={options.Value.PublicMaxAgeSeconds}";

    public void Invoke(HttpContext context, RequestDelegate next)
    {
        next(context);
        if (context.Request.Method == "GET" && context.Response.StatusCode == 200)
            context.Response.Headers["Cache-Control"] = context.User == null ? publicCacheControl : "private, no-store";
    }
}

public sealed class EndpointMiddleware : IMiddleware
{
    public void Invoke(HttpContext context, RequestDelegate next) => context.Endpoint.Handler(context);
}

// ---------------------------------------------------------------- controllers

public sealed class ProductsController(ICatalog catalog, PricingService pricing)
{
    public void Get(HttpContext context)
    {
        if (!int.TryParse(context.RouteValue, out int id)) { context.Response.Write(400, 0); return; }
        var product = catalog.Find(id);
        if (product == null) { context.Response.Write(404, 0); return; }
        context.Response.Write(200, pricing.PriceFor(product, context.User));
    }
}

public sealed class CartController(ICatalog catalog, ICartStore carts, PricingService pricing)
{
    public void Get(HttpContext context) => context.Response.Write(200, carts.TotalCents(context.User.Id));

    public void Add(HttpContext context)
    {
        if (!int.TryParse(context.RouteValue, out int id)) { context.Response.Write(400, 0); return; }
        var product = catalog.Find(id);
        if (product == null) { context.Response.Write(404, 0); return; }
        context.Response.Write(201, carts.Add(context.User.Id, pricing.PriceFor(product, context.User)));
    }
}

public sealed class AdminController(ICartStore carts)
{
    public void Stats(HttpContext context) => context.Response.Write(200, carts.TotalItems);
}

// ---------------------------------------------------------------- services

// Members and admins get a discount on everything. The user is a parameter now, so one
// instance serves every request.
public sealed class PricingService(IOptions<PricingOptions> options)
{
    readonly long memberPercent = 100L - options.Value.MemberDiscountPercent;

    public long PriceFor(Product product, User user) =>
        user != null && user.Role != "customer" ? product.PriceCents * memberPercent / 100 : product.PriceCents;
}

public interface ICatalog { Product Find(int id); }
public sealed class Catalog(List<Product> products) : ICatalog
{
    readonly Dictionary<int, Product> byId = products.ToDictionary(p => p.Id);
    public Product Find(int id) => byId.GetValueOrDefault(id);
}

public interface ITokenStore { User FindByToken(ReadOnlySpan<char> token); }

// Looks tokens up by a slice of the header, so the request never copies the token into a new string.
public sealed class TokenStore : ITokenStore
{
    readonly Dictionary<string, User>.AlternateLookup<ReadOnlySpan<char>> byToken;

    public TokenStore(Dictionary<string, User> tokens) =>
        byToken = new Dictionary<string, User>(tokens, StringComparer.Ordinal).GetAlternateLookup<ReadOnlySpan<char>>();

    public User FindByToken(ReadOnlySpan<char> token) => byToken.TryGetValue(token, out var user) ? user : null;
}

public interface ICartStore
{
    int Add(int userId, long priceCents);   // returns the number of items now in the cart
    long TotalCents(int userId);
    long TotalItems { get; }
}

public sealed class CartStore : ICartStore
{
    sealed class Cart { public int Items; public long TotalCents; }
    readonly Dictionary<int, Cart> carts = new();
    public long TotalItems { get; private set; }

    public int Add(int userId, long priceCents)
    {
        if (!carts.TryGetValue(userId, out var cart)) carts[userId] = cart = new Cart();
        cart.Items++;
        cart.TotalCents += priceCents;
        TotalItems++;
        return cart.Items;
    }

    public long TotalCents(int userId) => carts.TryGetValue(userId, out var cart) ? cart.TotalCents : 0;
}

public interface IRateLimiter { bool TryAcquire(int userId, long nowMs, int permitLimit, long windowMs); }

public sealed class FixedWindowRateLimiter : IRateLimiter
{
    readonly Dictionary<int, (long Window, int Count)> windows = new();

    public bool TryAcquire(int userId, long nowMs, int permitLimit, long windowMs)
    {
        long window = nowMs / windowMs;
        var (current, count) = windows.GetValueOrDefault(userId);
        if (current != window) count = 0;
        if (count >= permitLimit) return false;
        windows[userId] = (window, count + 1);
        return true;
    }
}

public interface IMetrics { void CountResponse(int statusCode); }
public sealed class Metrics : IMetrics
{
    readonly Dictionary<int, long> responsesByStatus = new();
    public void CountResponse(int statusCode) =>
        responsesByStatus[statusCode] = responsesByStatus.GetValueOrDefault(statusCode) + 1;
}

public interface ILogger { void Error(string message); }
public sealed class MemoryLogger : ILogger
{
    readonly List<string> errors = new();
    public void Error(string message) => errors.Add(message);
}
