// The framework: a small dependency-injection container, a middleware pipeline and the
// request/response types. The application that runs on it is in Middleware.cs.
// The container hasn't changed at all: it's just never called after startup any more.

public enum Lifetime { Singleton, Scoped, Transient }

// Register an implementation per service type, resolve by type, and the container builds the
// constructor arguments for you. Singletons live as long as the container, scoped services as
// long as one request's scope, transient services are created on every resolve.
public sealed class ServiceContainer
{
    sealed record Registration(Type Implementation, Lifetime Lifetime, object Instance);

    readonly Dictionary<Type, Registration> registrations = new();
    readonly Dictionary<Type, object> singletons = new();

    public void AddSingleton<TService>(TService instance) =>
        registrations[typeof(TService)] = new Registration(instance.GetType(), Lifetime.Singleton, instance);
    public void AddSingleton<TService, TImplementation>() where TImplementation : TService =>
        registrations[typeof(TService)] = new Registration(typeof(TImplementation), Lifetime.Singleton, null);
    public void AddSingleton<TService>() => AddSingleton<TService, TService>();
    public void AddScoped<TService, TImplementation>() where TImplementation : TService =>
        registrations[typeof(TService)] = new Registration(typeof(TImplementation), Lifetime.Scoped, null);
    public void AddScoped<TService>() => AddScoped<TService, TService>();
    public void AddTransient<TService>() =>
        registrations[typeof(TService)] = new Registration(typeof(TService), Lifetime.Transient, null);

    public Scope CreateScope() => new(this);

    internal object Resolve(Type type, Scope scope)
    {
        if (!registrations.TryGetValue(type, out var registration))
            throw new InvalidOperationException($"No service registered for {type.Name}");

        switch (registration.Lifetime)
        {
            case Lifetime.Singleton:
                if (registration.Instance != null) return registration.Instance;
                if (!singletons.TryGetValue(type, out var singleton))
                    singletons[type] = singleton = Create(registration.Implementation, scope);
                return singleton;
            case Lifetime.Scoped:
                if (!scope.Instances.TryGetValue(type, out var scoped))
                    scope.Instances[type] = scoped = Create(registration.Implementation, scope);
                return scoped;
            default:
                return Create(registration.Implementation, scope);
        }
    }

    // Resolve each constructor parameter by its type, then let Activator call the constructor.
    // (Every class here has exactly one public constructor.)
    object Create(Type implementation, Scope scope)
    {
        var parameters = implementation.GetConstructors().Single().GetParameters();
        var arguments = new object[parameters.Length];
        for (int i = 0; i < parameters.Length; i++)
            arguments[i] = Resolve(parameters[i].ParameterType, scope);
        return Activator.CreateInstance(implementation, arguments);
    }
}

// One request's view of the container: scoped services are shared within it.
public sealed class Scope(ServiceContainer container)
{
    internal Dictionary<Type, object> Instances { get; } = new();
    public object Get(Type type) => container.Resolve(type, this);
    public T Get<T>() => (T)Get(typeof(T));
}

// Settings as flat "Section:Key" pairs, the way appsettings.json looks once it's loaded.
public sealed class Configuration(Dictionary<string, string> values)
{
    public string this[string key] => values.GetValueOrDefault(key);
}

// Fills an options class from its section: RateLimitOptions.PermitLimit <- "RateLimit:PermitLimit".
public static class OptionsBinder
{
    public static T Bind<T>(Configuration configuration) where T : new()
    {
        var options = new T();
        var section = typeof(T).Name.Replace("Options", "");
        foreach (var property in typeof(T).GetProperties())
        {
            var text = configuration[$"{section}:{property.Name}"];
            if (text != null)
                property.SetValue(options, Convert.ChangeType(text, property.PropertyType, CultureInfo.InvariantCulture));
        }
        return options;
    }
}

// Bound once, for the life of the app.
public interface IOptions<T> { T Value { get; } }
public sealed class Options<T>(Configuration configuration) : IOptions<T> where T : new()
{
    public T Value { get; } = OptionsBinder.Bind<T>(configuration);
}

// Bound again for every scope (request), so a settings change applies from the next request on.
public interface IOptionsSnapshot<T> { T Value { get; } }
public sealed class OptionsSnapshot<T>(Configuration configuration) : IOptionsSnapshot<T> where T : new()
{
    public T Value { get; } = OptionsBinder.Bind<T>(configuration);
}

public delegate void RequestDelegate(HttpContext context);

public interface IMiddleware
{
    void Invoke(HttpContext context, RequestDelegate next);
}

public sealed class HttpResponse
{
    public int StatusCode { get; set; } = 200;
    public long Value { get; set; }    // stands in for the JSON body
    public Dictionary<string, string> Headers { get; } = new();

    public void Write(int statusCode, long value) { StatusCode = statusCode; Value = value; }

    internal void Reset() { StatusCode = 200; Value = 0; Headers.Clear(); }
}

// One context for the server, reset for every request. The per-request state that used to live
// in scoped services (the signed-in user, the route value) is a plain field here.
public sealed class HttpContext
{
    public Request Request { get; private set; }
    public HttpResponse Response { get; } = new();
    public Endpoint Endpoint { get; set; }
    public User User { get; set; }

    // The {parameter} part of the path, as a slice of it: "/products/42" -> "42". No substring.
    public ReadOnlySpan<char> RouteValue => Request.Path.AsSpan(routeStart, routeLength);
    int routeStart, routeLength;
    internal void SetRouteValue(int start, int length) { routeStart = start; routeLength = length; }

    internal void Reset(Request request)
    {
        Request = request;
        Response.Reset();
        Endpoint = null;
        User = null;
        routeStart = routeLength = 0;
    }
}

// Policy is null for anonymous endpoints, "user" for any signed-in user, or a role name.
public sealed class Endpoint(string method, string template, string policy, RequestDelegate handler)
{
    public string Method { get; } = method;
    public string Template { get; } = template;
    public string Policy { get; } = policy;
    public RequestDelegate Handler { get; } = handler;
    internal string[] Segments { get; } = template.Split('/', StringSplitOptions.RemoveEmptyEntries);
}

public sealed class RouteTable
{
    readonly List<Endpoint> endpoints = new();

    public RouteTable Map(string method, string template, string policy, RequestDelegate handler)
    {
        endpoints.Add(new Endpoint(method, template, policy, handler));
        return this;
    }

    // Walks the path segment by segment as slices of the original string: no Split, no dictionary.
    // A template may have one {parameter}; its position in the path goes into context.RouteValue.
    public Endpoint Match(HttpContext context)
    {
        var request = context.Request;
        foreach (var endpoint in endpoints)
        {
            if (endpoint.Method != request.Method) continue;
            if (TryMatch(endpoint.Segments, request.Path, out int start, out int length))
            {
                context.SetRouteValue(start, length);
                return endpoint;
            }
        }
        return null;
    }

    static bool TryMatch(string[] segments, ReadOnlySpan<char> path, out int start, out int length)
    {
        start = length = 0;
        int position = 0;
        foreach (var segment in segments)
        {
            while (position < path.Length && path[position] == '/') position++;
            if (position == path.Length) return false;
            int end = path[position..].IndexOf('/');
            end = end < 0 ? path.Length : position + end;

            if (segment[0] == '{') { start = position; length = end - position; }
            else if (!path[position..end].SequenceEqual(segment)) return false;
            position = end;
        }
        while (position < path.Length && path[position] == '/') position++;
        return position == path.Length;
    }
}

public interface ITracer
{
    SpanCounter Counter(string name);
    long SpanCount { get; }
}

public sealed class SpanCounter { public long Count; }

// Each middleware asks for its counter once, when the pipeline is built, and bumps it per request.
public sealed class Tracer : ITracer
{
    readonly Dictionary<string, SpanCounter> spansByName = new();
    public long SpanCount => spansByName.Values.Sum(c => c.Count);

    public SpanCounter Counter(string name)
    {
        if (!spansByName.TryGetValue(name, out var counter)) spansByName[name] = counter = new SpanCounter();
        return counter;
    }
}

// Built once at startup. Every middleware is a singleton whose dependencies were all resolved
// by the container when it was created; nothing in the request path touches the container.
public sealed class PipelineBuilder
{
    readonly List<Type> middleware = new();

    public PipelineBuilder Use<T>() where T : IMiddleware
    {
        middleware.Add(typeof(T));
        return this;
    }

    public RequestDelegate Build(Scope scope)
    {
        var tracer = scope.Get<ITracer>();
        RequestDelegate next = context => context.Response.Write(404, 0);
        for (int i = middleware.Count - 1; i >= 0; i--)
        {
            var component = (IMiddleware)scope.Get(middleware[i]);
            var spans = tracer.Counter(middleware[i].Name);
            var inner = next;
            next = context =>
            {
                try { component.Invoke(context, inner); }
                finally { spans.Count++; }
            };
        }
        return next;
    }
}

public static class Server
{
    public static Report Run(Input input)
    {
        var services = new ServiceContainer();
        Startup.ConfigureServices(services, input);
        var root = services.CreateScope();
        var app = Startup.ConfigurePipeline(new PipelineBuilder()).Build(root);

        var report = new Report();
        var context = new HttpContext();
        foreach (var request in input.Requests)
        {
            context.Reset(request);
            app(context);
            report.Record(context.Response.StatusCode, context.Response.Value, context.Response.Headers.Count);
        }

        report.Spans = root.Get<ITracer>().SpanCount;
        return report;
    }
}
