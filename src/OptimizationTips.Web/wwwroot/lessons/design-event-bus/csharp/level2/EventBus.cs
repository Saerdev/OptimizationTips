using System.Reflection;

// Marks a public method as an event handler. Its single parameter says which events it wants:
// a concrete event type, or an interface such as IDomainEvent to receive every event.
[AttributeUsage(AttributeTargets.Method)]
public sealed class SubscribeAttribute : Attribute;

// The same bus and the same API. Reflection now runs once, at registration: each handler method
// becomes a delegate, and the handlers for an event type are worked out the first time that type
// is published, then kept in a dictionary.
public sealed class EventBus
{
    sealed record Subscription(Type EventType, Action<object> Handler);

    readonly List<Subscription> subscriptions = new();
    readonly Dictionary<Type, Action<object>[]> handlersByType = new();

    static readonly MethodInfo CreateHandlerMethod =
        typeof(EventBus).GetMethod(nameof(CreateHandler), BindingFlags.NonPublic | BindingFlags.Static);

    public void Register(object subscriber)
    {
        foreach (var method in subscriber.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public))
        {
            if (method.GetCustomAttribute<SubscribeAttribute>() == null) continue;
            var parameters = method.GetParameters();
            if (parameters.Length != 1)
                throw new InvalidOperationException($"{method.Name} must take exactly one event parameter");
            var eventType = parameters[0].ParameterType;
            var handler = (Action<object>)CreateHandlerMethod.MakeGenericMethod(eventType).Invoke(null, [subscriber, method]);
            subscriptions.Add(new Subscription(eventType, handler));
        }
        handlersByType.Clear(); // the new subscriber may want event types that were already resolved
    }

    // A typed delegate bound to the subscriber, wrapped so the bus can call it with an object.
    static Action<object> CreateHandler<TEvent>(object target, MethodInfo method)
    {
        var typed = (Action<TEvent>)Delegate.CreateDelegate(typeof(Action<TEvent>), target, method);
        return e => typed((TEvent)e);
    }

    public void Publish(object domainEvent)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        var eventType = domainEvent.GetType();
        if (!handlersByType.TryGetValue(eventType, out var handlers))
        {
            // First event of this type: find its subscribers once, interface subscribers included.
            handlers = subscriptions.Where(s => s.EventType.IsAssignableFrom(eventType)).Select(s => s.Handler).ToArray();
            handlersByType[eventType] = handlers;
        }
        foreach (var handler in handlers) handler(domainEvent);
    }
}
