// The application: its settings, services, middleware and endpoints, and how they're wired together.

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
        services.AddSingleton(Routes());

        // Snapshots, so a settings change applies from the next request on without a restart.
        services.AddScoped<IOptionsSnapshot<CorsOptions>, OptionsSnapshot<CorsOptions>>();
        services.AddScoped<IOptionsSnapshot<RateLimitOptions>, OptionsSnapshot<RateLimitOptions>>();
        services.AddScoped<IOptionsSnapshot<PricingOptions>, OptionsSnapshot<PricingOptions>>();
        services.AddScoped<IOptionsSnapshot<CachingOptions>, OptionsSnapshot<CachingOptions>>();

        services.AddScoped<IUserContext, UserContext>();
        services.AddScoped<PricingService>();
        services.AddTransient<ProductsController>();
        services.AddTransient<CartController>();
        services.AddTransient<AdminController>();

        // The middleware are created once, when the pipeline is built. Anything scoped they need,
        // they ask the request for: context.RequestServices.Get<T>().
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

    static RouteTable Routes() => new RouteTable()
        .Map("GET", "/health", null, context => context.Response.Write(200, 1))
        .Map("GET", "/products/{id}", null, context => context.RequestServices.Get<ProductsController>().Get(context))
        .Map("GET", "/cart", "user", context => context.RequestServices.Get<CartController>().Get(context))
        .Map("POST", "/cart/items/{id}", "user", context => context.RequestServices.Get<CartController>().Add(context))
        .Map("GET", "/admin/stats", "admin", context => context.RequestServices.Get<AdminController>().Stats(context));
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
public sealed class CorsMiddleware : IMiddleware
{
    public void Invoke(HttpContext context, RequestDelegate next)
    {
        if (context.Request.Headers.TryGetValue("Origin", out var origin) &&
            context.RequestServices.Get<IOptionsSnapshot<CorsOptions>>().Value.AllowedOrigins.Split(';').Contains(origin))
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
        var user = context.RequestServices.Get<IUserContext>();
        if (context.Request.Headers.TryGetValue("Authorization", out var header) &&
            header.StartsWith("Bearer ", StringComparison.Ordinal))
        {
            user.User = tokens.FindByToken(header.Substring("Bearer ".Length));
        }
        next(context);
    }
}

public sealed class RoutingMiddleware(RouteTable routes) : IMiddleware
{
    public void Invoke(HttpContext context, RequestDelegate next)
    {
        context.Endpoint = routes.Match(context.Request.Method, context.Request.Path, context.RouteValues);
        if (context.Endpoint == null) { context.Response.Write(404, 0); return; }
        next(context);
    }
}

public sealed class AuthorizationMiddleware : IMiddleware
{
    public void Invoke(HttpContext context, RequestDelegate next)
    {
        var user = context.RequestServices.Get<IUserContext>();
        var policy = context.Endpoint.Policy;
        if (policy != null)
        {
            if (user.User == null) { context.Response.Write(401, 0); return; }
            if (policy != "user" && user.User.Role != policy) { context.Response.Write(403, 0); return; }
        }
        next(context);
    }
}

// Each signed-in user may make PermitLimit changes (POSTs) per window.
public sealed class RateLimitingMiddleware(IRateLimiter limiter) : IMiddleware
{
    public void Invoke(HttpContext context, RequestDelegate next)
    {
        var user = context.RequestServices.Get<IUserContext>();
        if (context.Request.Method != "POST" || user.User == null) { next(context); return; }

        var options = context.RequestServices.Get<IOptionsSnapshot<RateLimitOptions>>().Value;
        if (!limiter.TryAcquire(user.User.Id, context.Request.TimestampMs, options.PermitLimit, options.WindowMs))
        {
            context.Response.Write(429, 0);
            return;
        }
        next(context);
    }
}

// Successful anonymous GETs can be cached by the CDN; anything personal must not be.
public sealed class CachingMiddleware : IMiddleware
{
    public void Invoke(HttpContext context, RequestDelegate next)
    {
        next(context);
        if (context.Request.Method != "GET" || context.Response.StatusCode != 200) return;
        var user = context.RequestServices.Get<IUserContext>();
        context.Response.Headers["Cache-Control"] = user.User == null
            ? $"public, max-age={context.RequestServices.Get<IOptionsSnapshot<CachingOptions>>().Value.PublicMaxAgeSeconds}"
            : "private, no-store";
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
        if (!int.TryParse(context.RouteValues["id"], out int id)) { context.Response.Write(400, 0); return; }
        var product = catalog.Find(id);
        if (product == null) { context.Response.Write(404, 0); return; }
        context.Response.Write(200, pricing.PriceFor(product));
    }
}

public sealed class CartController(ICatalog catalog, ICartStore carts, PricingService pricing, IUserContext user)
{
    public void Get(HttpContext context) => context.Response.Write(200, carts.TotalCents(user.User.Id));

    public void Add(HttpContext context)
    {
        if (!int.TryParse(context.RouteValues["id"], out int id)) { context.Response.Write(400, 0); return; }
        var product = catalog.Find(id);
        if (product == null) { context.Response.Write(404, 0); return; }
        context.Response.Write(201, carts.Add(user.User.Id, pricing.PriceFor(product)));
    }
}

public sealed class AdminController(ICartStore carts)
{
    public void Stats(HttpContext context) => context.Response.Write(200, carts.TotalItems);
}

// ---------------------------------------------------------------- services

public interface IUserContext { User User { get; set; } }
public sealed class UserContext : IUserContext { public User User { get; set; } }

// Members and admins get a discount on everything.
public sealed class PricingService(IUserContext user, IOptionsSnapshot<PricingOptions> options)
{
    public long PriceFor(Product product) =>
        user.User != null && user.User.Role != "customer"
            ? product.PriceCents * (100L - options.Value.MemberDiscountPercent) / 100
            : product.PriceCents;
}

public interface ICatalog { Product Find(int id); }
public sealed class Catalog(List<Product> products) : ICatalog
{
    readonly Dictionary<int, Product> byId = products.ToDictionary(p => p.Id);
    public Product Find(int id) => byId.GetValueOrDefault(id);
}

public interface ITokenStore { User FindByToken(string token); }
public sealed class TokenStore(Dictionary<string, User> tokens) : ITokenStore
{
    public User FindByToken(string token) => tokens.GetValueOrDefault(token);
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
