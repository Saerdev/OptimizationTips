### Build the chain once

Nothing about the *shape* of the pipeline changes between requests: the same ten middleware, in the same order, with the same tracing around each. Only the request and its user change. So build the chain at startup and reuse it.

**What changed in the structure:**

- The middleware are registered as **singletons** (`AddSingleton<AuthenticationMiddleware>()`), and `Server.Run` calls `Build` once, before the request loop. The result is one composed `RequestDelegate`: ten tracing closures, each holding its middleware and the next delegate, created once.
- A singleton can't take a scoped service in its constructor (it would keep the first request's user forever), so the middleware that need one ask the request for it instead:

```csharp
public sealed class AuthenticationMiddleware(ITokenStore tokens) : IMiddleware
{
    public void Invoke(HttpContext context, RequestDelegate next)
    {
        var user = context.RequestServices.Get<IUserContext>();
        ...
```

Singleton dependencies (`ITokenStore`, `IRateLimiter`, `RouteTable`) stay in the constructor. This is also what ASP.NET Core does for its convention-based middleware: one instance for the app, with scoped services passed to `Invoke` per request.

A side effect: a settings snapshot is now resolved only when a middleware actually needs it. `CorsMiddleware` binds `CorsOptions` only when the request has an `Origin` header, and `RateLimitingMiddleware` only for signed-in POSTs. With constructor injection, every snapshot was bound whether it was used or not.

### What it saves

| Per request | Level 1 | Level 2 |
|---|---|---|
| middleware created by reflection | 10 | 0 |
| tracing closures created | 10 | 0 |
| scoped services and controllers created by reflection | 4 to 7 | 1 to 6 |
| settings bound | 3 or 4 | 0 to 3 |

At 12,000 requests: **79 ms → 27.6 ms**, about **2.9× faster** (2.3 µs per request).

### What's still on the hot path

The chain is built once, but each request still creates a `Scope`, and the container still builds `UserContext`, `PricingService`, the controller and some options snapshots by reflection. The request also still allocates its `HttpContext`, a route-values dictionary, the `Split` of the path, the token `Substring`, the CORS `Split` and the `Cache-Control` string, plus a `Span` object per middleware.

The service-locator calls (`context.RequestServices.Get<T>()`) also hide dependencies. You can't see from a constructor what a middleware needs any more. That's a readability cost, and level 3 removes it again.

The remaining question is: which of these objects really have to be different for each request? Almost none of them. The user is the only state here that's truly per request, and it's one reference.
