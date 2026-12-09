## Takeaways

- **An event is a loop over its subscribers.** `Damaged?.Invoke(...)` calls every delegate on the list, synchronously. Raise it 280 times a frame with 1,000 subscribers and you've written a nested loop of 280,000 calls per frame, it just doesn't look like one.
- **"Every listener filters every event" is quadratic.** A shared event that instances subscribe to and then check `if (e.Target != me) return;` costs events × listeners. Route by data instead: one system owns all the bars and indexes the right one.
- **Queue events as structs.** Small value types with ids, pushed into one reused array per type, cost a few bytes and no allocation. The systems that consume them run at a fixed point in the frame, in an order that's written down in one place.
- **Queues make the frame order explicit.** Immediate callbacks nest (death → loot → gold → achievement → sound) in whatever order constructors subscribed. A system list says exactly who runs after whom, and nobody changes game state while another system is halfway through its loop.
- **Batch the expensive part.** Once a system sees the whole frame, it can do its costly work once per thing that changed: rebuild a bar once however often it was hit, format only the log lines on screen, cap sounds by counting.
- **Check that the semantics survive.** Results only stay identical if the rules don't depend on reacting mid-frame. Monotonic counters, per-frame caps and "what's on screen at the end of the frame" are safe; anything that changes the outcome of the next shot is gameplay, not a listener.

### What this design costs you

The event bus in level 1 is genuinely easier to extend: a new feature is a new class with a constructor that subscribes, and it can react to anything at any moment. With queues, a new feature is a new system that has to be put in the right place in the frame order, and it can only react to events produced *before* it runs (an event produced later waits until next frame, or needs a second pass). Debugging changes too: a stack trace no longer shows "who caused this", because the event was pushed long before it was handled; you'll want the cause in the event itself. And batching gives up per-event detail on purpose: a system that only rebuilds the last health label can't animate each hit separately without keeping more data.

The immediate design is the right call for things that happen rarely: menu buttons, settings changes, a level loading, a quest completing. A few dozen events per second through C# events costs nothing and the decoupling is worth it. Switch to queues for the per-frame firehose: damage, collisions, footsteps, network updates.

### When *not* to bother

If an event has a handful of subscribers and fires a few times a frame, leave it as a C# event. Fixing the fan-out alone (subscribe each bar to its own unit, or have one bar manager look up the bar by id) gets most of level 2's win with one small change; reach for full queues when you also need a predictable order or want to batch. And measure first: if the frame is spent drawing, not in event handlers, none of this shows up.
