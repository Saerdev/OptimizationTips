### Remove the dead in one pass with `RemoveAll`

One line changes:

```csharp
particles.RemoveAll(p => p.Life <= 0);
```

`RemoveAll` walks the list once with two positions: `read` visits every particle, and `write` is where the next survivor belongs. Each survivor is copied at most once, straight to its new slot, and the leftover tail is cleared at the end. No copy of the list, no search, no shifting the tail once per dead particle.

| | Clean-up work at 2,500 particles |
|---|---|
| Level 1 | ≈ 84 million slots searched or shifted, plus a list copy every frame |
| Level 2 | ≈ 1.2 million predicate calls (one per live particle per frame) |

That makes the clean-up **O(n)** per frame, the same as the update itself, so the whole run is **O(f·n)**: double the particles, double the time.

### What's still slow

- **Every spark is still a `new Particle`.** That's about 22,000 objects in 5 seconds, each a separate allocation the GC has to track and later sweep. Gen-0 collections are fast, but they still stop your code while they run, and they happen *because* of the explosion, right when the frame is busiest.
- **The data is scattered.** The list holds references; the particles themselves are objects on the heap, each with a 16-byte header in front of its 20 bytes of data. The update loop follows a pointer per particle, and the order on the heap drifts from the order in the list as particles die and get collected.

Neither changes the Big-O; both are about constant factors and frame-time spikes. Level 3 gets rid of them.
