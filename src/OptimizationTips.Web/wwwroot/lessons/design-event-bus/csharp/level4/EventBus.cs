// A handler that receives every event of one type published since the last flush, in order.
public delegate void BatchHandler<T>(ReadOnlySpan<T> events);

// Typed channels as before, but Publish only appends the event to its channel's buffer. Flush
// hands each channel's buffer to its handlers in one call: one delegate call per handler per
// batch instead of one per event, and each handler runs a tight loop over a contiguous array.
public sealed class EventBus
{
    interface IChannel
    {
        void Flush();
    }

    sealed class Channel<T> : IChannel
    {
        T[] buffer = new T[256];
        int count;
        public BatchHandler<T>[] Handlers = [];

        public void Add(T domainEvent)
        {
            if (count == buffer.Length) Array.Resize(ref buffer, buffer.Length * 2);
            buffer[count++] = domainEvent;
        }

        public void Flush()
        {
            if (count == 0) return;
            var batch = new ReadOnlySpan<T>(buffer, 0, count);
            foreach (var handler in Handlers) handler(batch);
            count = 0;
        }
    }

    IChannel[] channels = new IChannel[8]; // channels[EventTypeId<T>.Value] is a Channel<T>

    public void Subscribe<T>(BatchHandler<T> handler) where T : struct, IDomainEvent
    {
        ArgumentNullException.ThrowIfNull(handler);
        int id = EventTypeId<T>.Value;
        if (id >= channels.Length) Array.Resize(ref channels, Math.Max(channels.Length * 2, id + 1));
        var channel = (Channel<T>)(channels[id] ??= new Channel<T>());
        channel.Handlers = [.. channel.Handlers, handler];
    }

    public void Publish<T>(T domainEvent) where T : struct, IDomainEvent
    {
        int id = EventTypeId<T>.Value;
        if ((uint)id < (uint)channels.Length && channels[id] is Channel<T> channel) channel.Add(domainEvent);
        // nobody listens: the event is dropped, as before
    }

    // Delivers everything buffered, channel by channel. Within a type, events arrive in the order
    // they were published; across types, they don't (all OrderPlaced, then all StockReserved, ...).
    public void Flush()
    {
        foreach (var channel in channels) channel?.Flush();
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
