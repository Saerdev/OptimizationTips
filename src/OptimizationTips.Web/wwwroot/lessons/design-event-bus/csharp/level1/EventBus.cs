using System.Reflection;

// Marks a public method as an event handler. Its single parameter says which events it wants:
// a concrete event type, or an interface such as IDomainEvent to receive every event.
[AttributeUsage(AttributeTargets.Method)]
public sealed class SubscribeAttribute : Attribute;

// An in-process publish/subscribe bus. Publishers don't know who listens; subscribers don't know
// who publishes. Register any object and its [Subscribe] methods are found automatically.
public sealed class EventBus
{
    sealed record Subscription(Type EventType, object Target, MethodInfo Method);

    readonly List<Subscription> subscriptions = new();

    public void Register(object subscriber)
    {
        foreach (var method in subscriber.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public))
        {
            if (method.GetCustomAttribute<SubscribeAttribute>() == null) continue;
            var parameters = method.GetParameters();
            if (parameters.Length != 1)
                throw new InvalidOperationException($"{method.Name} must take exactly one event parameter");
            subscriptions.Add(new Subscription(parameters[0].ParameterType, subscriber, method));
        }
    }

    // Delivers the event to every subscriber whose parameter type accepts it, including
    // subscribers to an interface or base type.
    public void Publish(object domainEvent)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        var eventType = domainEvent.GetType();
        foreach (var subscription in subscriptions)
        {
            if (subscription.EventType.IsAssignableFrom(eventType))
                subscription.Method.Invoke(subscription.Target, [domainEvent]);
        }
    }
}
