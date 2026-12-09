### Resolve everything at startup, and let the request carry its own state

Level 2 still creates scoped services for every request because of a modelling choice: per-request *data* (who is signed in) was modelled as a per-request *service* (`IUserContext`). That one scoped service forced `PricingService` and the controllers to be scoped or transient too, because they depend on it. Move the data onto the request, and every service can be a singleton.

**What changed in the structure:**

- **The user lives on the context.** `HttpContext.User` replaces `IUserContext`. `PricingService.PriceFor(product, user)` takes the user as a parameter, so one instance serves every request. ASP.NET Core does the same: `HttpContext.User`, not a scoped service.
- **Everything is a singleton**: services, controllers, middleware. The container is exactly the same reflection-based container as before, but it's now only called at startup. After `Build`, nothing touches it.
- **Endpoints are bound once.** `Routes` resolves the controllers at startup and maps `products.Get` as the handler delegate, instead of a lambda that resolves a controller per request.
- **Settings are bound once** (`IOptions<T>`), and middleware work out what they can from them in their constructor: `CorsMiddleware` turns the origin list into a `HashSet` once, and `CachingMiddleware` formats its `"public, max-age=60"` header once.
- **One `HttpContext` for the server**, reset before each request. The route value is a slice of the path (`ReadOnlySpan<char>`) instead of a dictionary entry, the router compares path segments as slices instead of calling `Split`, and `TokenStore` looks tokens up by a slice of the header through a `Dictionary` **alternate lookup**, so there's no `Substring`.
- **Tracing counters are fetched once.** Each tracing closure holds its own `SpanCounter` and increments it, instead of allocating a `Span` and looking up the middleware's name in a dictionary.

### What's left per request

Ten middleware calls through the prebuilt chain, two lookups in the request's header dictionary, a token lookup, a route match, a product or cart lookup, and up to five response header writes into a dictionary that is reused. No allocations.

| | Time at 12,000 requests | Per request | vs. level 1 |
|---|---|---|---|
| Level 1: built per request | 79 ms | 6.6 µs | 1× |
| Level 2: chain built once | 27.6 ms | 2.3 µs | 2.9× |
| Level 3: everything built once | 2.0 ms | 0.17 µs | **39×** |

Every level produces the same responses (status, value and header count) and the same number of spans, so the checksum matches.

### What it costs

- **Settings don't reload.** `IOptionsSnapshot` gave you new settings on the next request. With `IOptions`, a change needs a restart, or an explicit reload hook (`IOptionsMonitor.OnChange` in ASP.NET Core) that rebuilds whatever the middleware precomputed.
- **Singletons must be safe to share.** Everything here runs on one thread. In a real server, requests run in parallel, so a singleton with mutable state (the cart store, the rate limiter, the metrics) needs a lock or concurrent collections. Scoped services gave you isolation for free.
- **The reused context is a trap for async code.** One context per server only works because requests run one at a time. Real servers pool contexts per connection and must never hand out one that an earlier request might still be using. Kestrel does this for you; a hand-written pool is easy to get wrong.
- **A span is only valid while the request is.** `context.RouteValue` points into the request's path. Copy it into a string before storing it anywhere.
