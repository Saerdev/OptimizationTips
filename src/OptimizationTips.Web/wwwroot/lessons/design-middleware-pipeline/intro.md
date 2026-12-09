## The ticket

> **API-582:** The shop API needs 6 instances to handle Black Friday traffic in the load test, and the profiler says most of the CPU goes to "framework stuff" before our handlers even run. `GET /health` costs nearly as much as `GET /products/42`. Find out what the pipeline is doing per request.

The shop's API runs on a small in-house framework (older services can't move to ASP.NET Core yet). It looks familiar on purpose: a **dependency-injection container** with singleton, scoped and transient lifetimes, and a **middleware pipeline**. Each request passes through ten middleware: error handling, metrics, security headers, CORS, authentication, routing, authorization, rate limiting, cache headers, and finally the endpoint, which calls a controller. Every middleware gets a tracing span around it.

The code is the kind people praise in code review. Every middleware takes its dependencies in its **constructor**, including the scoped ones like the signed-in user and the settings. Settings are read through `IOptionsSnapshot<T>`, so a configuration change takes effect on the next request without a restart. Nothing is static, everything can be replaced in a test, and adding a middleware is one `Use<T>()` line.

There's a catch, though. A middleware that takes a *scoped* service in its constructor can only be created inside a scope, so the pipeline is **built per request**: the container creates ten middleware, their scoped dependencies and a controller by reflection, binds three or four settings classes from configuration, and the builder wraps each middleware in a fresh closure. Then the request does its actual work: a couple of dictionary lookups. With 12,000 requests in this recording, that adds up to about **180,000 objects built by reflection**.

### What you'll learn

- What a DI container does on every `Resolve`, and why "per request" lifetimes multiply it
- **Build once, run many**: composing the pipeline into one delegate at startup
- Why scoped services pull work onto the hot path, and how to move per-request state onto the request itself
- Finding the allocations a request doesn't need: closures, scopes, `Split`, `Substring`, interpolated strings
- What ASP.NET Core does (and doesn't do) for you here, and what the fast design gives up
