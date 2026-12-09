### The original: the pipeline is built for every request

Open the two files side by side. `Pipeline.cs` is the framework: a container, the `PipelineBuilder`, `HttpContext` and a router. `Middleware.cs` is the app. `Startup.ConfigureServices` registers every service with a lifetime, and `ConfigurePipeline` lists the ten middleware in order.

Each middleware asks for what it needs in its constructor:

```csharp
public sealed class AuthenticationMiddleware(ITokenStore tokens, IUserContext user) : IMiddleware
```

`IUserContext` is **scoped**: it holds the user for *this* request. The settings come in as `IOptionsSnapshot<T>`, which is scoped too. A singleton can't hold a scoped service, so the middleware must be **transient**, created inside the request's scope. So `Server.Run` does this for each request:

1. create a `Scope` and an `HttpContext`
2. `pipeline.Build(scope)`: resolve all ten middleware from the scope, and wrap each one in a new tracing closure
3. run the chain

It's a clean design, and ASP.NET Core supports it (factory-activated `IMiddleware` is resolved per request in the same way). The cost is in step 2.

### What one `Resolve` costs

`ServiceContainer.Create` is the textbook container: find the constructor, ask for its parameters, resolve each one by `Type`, and call `Activator.CreateInstance(type, arguments)`. All of that is reflection. `GetConstructors()` and `GetParameters()` return new arrays on every call. `Activator.CreateInstance` with arguments has to match them against the constructors at run time, like overload resolution, before it can call one.

Here is what a typical `GET /products/42` builds before a single product is looked up:

| Per request | Count |
|---|---|
| middleware created with `Activator.CreateInstance` | 10 |
| scoped services: `UserContext`, `PricingService`, 4 options snapshots | 6 |
| controller (transient) | 1 |
| settings bound from configuration (`GetProperties`, `SetValue`, `Convert.ChangeType`) | 4 |
| tracing closures and `Span` objects | 10 + 10 |
| `Scope`, its dictionary, `HttpContext`, response, two more dictionaries | 6 |
| `path.Split`, the token `Substring`, the CORS origin `Split` | 3+ |

That's 14 to 17 objects built by reflection per request, depending on the route. Counting the reflection arrays, argument arrays and boxed settings values, that's more than 100 allocations. The request's real work is a token lookup, a product lookup and a few comparisons.

At the default size, 12,000 requests take about **79 ms** natively: **6.6 µs per request**. One core could serve about 150,000 requests a second if it did nothing else, and that sounds like plenty, until you notice the endpoint work is under 0.2 µs of it. Over 95% of the CPU goes to building the machinery and throwing it away. In the browser's interpreter, where reflection is much slower, the run takes seconds.

### Why it's easy to miss

None of these lines is wrong by itself. Constructor injection is the recommended style, and scoped lifetimes are the right way to model "per request". The cost comes from combining them: a scoped dependency makes everything that holds it per-request too, so one `IUserContext` parameter pulls the middleware, and the pipeline built from them, onto the hot path. A profiler shows it as many small costs spread across `RuntimeType`, `Activator` and the GC, not as one slow method.

> **Spot it in code review:** a long-lived component (middleware, handler, filter) that takes a scoped or per-request dependency in its constructor, or a pipeline, client or serializer built inside a per-request method. Ask: "how many times does this run, and does anything in it change between runs?"

Press **Run** to see the timing, then move on to level 2.
