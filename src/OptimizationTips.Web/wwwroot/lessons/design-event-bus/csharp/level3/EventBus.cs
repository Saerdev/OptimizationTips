// The bus is now generic all the way down. Each event type has its own channel, an array of
// Action<T>, found by a small integer id assigned once per T. Publishing a struct event passes it
// to each handler by value: nothing is boxed, looked up by Type, or invoked through reflection.
public sealed class EventBus
{
    object[] channels = new object[8]; // channels[EventTypeId<T>.Value] is an Action<T>[]

    public void Subscribe<T>(Action<T> handler) where T : struct, IDomainEvent
    {
        ArgumentNullException.ThrowIfNull(handler);
        int id = EventTypeId<T>.Value;
        if (id >= channels.Length) Array.Resize(ref channels, Math.Max(channels.Length * 2, id + 1));
        var current = (Action<T>[])channels[id] ?? [];
        // Subscribing is rare, so copy: a publish in progress never sees a half-updated array.
        channels[id] = (Action<T>[])[.. current, handler];
    }

    public void Publish<T>(T domainEvent) where T : struct, IDomainEvent
    {
        int id = EventTypeId<T>.Value;
        if ((uint)id >= (uint)channels.Length || channels[id] is not Action<T>[] handlers) return; // nobody listens
        foreach (var handler in handlers) handler(domainEvent);
    }
}

// A dense id per event type, assigned the first time the type is used. A static field of a
// generic class exists once per T, so reading it is a plain memory load: no dictionary, no Type.
static class EventTypeIds
{
    public static int Count;
}

static class EventTypeId<T>
{
    public static readonly int Value = EventTypeIds.Count++;
}
