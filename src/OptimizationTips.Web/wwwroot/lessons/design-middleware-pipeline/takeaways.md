## Takeaways

- **Build once, run many.** Anything whose shape doesn't change between requests (the pipeline, the delegates, the object graph, parsed settings, header values) should be built at startup. A request should only *run* what was built.
- **Lifetimes are contagious.** One scoped dependency makes everything that holds it scoped too, and everything built per request runs on the hot path. Look at what's scoped, and ask whether it's really a *service* or just per-request *data*.
- **Per-request data belongs on the request.** The signed-in user, route values and correlation ids travel on the context (`HttpContext.User`, `Items`, features), or as method parameters. Then the services that use them can be singletons.
- **A DI container is a reflection engine.** Every `Resolve` of a transient or scoped type finds a constructor, resolves its parameters and calls it. Production containers compile those steps into delegates, so they're much cheaper than this one, but they still run once per object per request.
- **`IOptionsSnapshot` rebinds per request.** That's the feature: it's also the cost. Use `IOptions` for settings that don't change, or `IOptionsMonitor` to recompute only when they do.
- **Hunt the small allocations last.** `Split`, `Substring`, interpolated strings and closures in the request path are worth removing once the big structural costs are gone; spans and alternate lookups make that easy in modern .NET.

### When *not* to bother

If your handlers do real work (a database query, a call to another service, rendering a page), a few microseconds of pipeline per request is noise, and level 1's design is perfectly fine. In ASP.NET Core, the framework already builds the pipeline once and its container compiles activators, so you get most of level 2 for free. Don't write your own framework to fix this. Move scoped dependencies out of constructors of hot singletons, and check for per-request `IOptionsSnapshot`, `new HttpClient()`, `new JsonSerializerOptions()` and compiled regexes built per call.

### What this design costs you

- **Hidden concurrency requirements.** Scoped services are isolated per request; singletons are shared by every request at once. In a multi-threaded server, every mutable singleton needs a lock or a concurrent collection, and a bug there is a data race in production rather than a failing test.
- **Settings reload needs work.** Level 1 picks up a changed setting on the next request. Level 3 precomputes values from settings at startup, so a change needs a restart or a reload hook that recomputes them.
- **Less freedom to inject per-request things.** With a scoped design, any class can ask for "the current user" in its constructor. With everything as singletons, per-request data has to be passed down as parameters or read from the context, which adds a parameter to methods that used to be simpler.
- **Reusing the context is risky.** A pooled or reused context must never be touched by a request that has finished. Leave pooling to the framework (Kestrel does it), and be careful with spans that point into the request.
- **When the original is the right call.** For internal tools, admin APIs, background jobs and anything where a request does milliseconds of real work, the scoped, constructor-injected design is simpler to reason about and safer under concurrency. Choose it, and measure before you trade it away.
