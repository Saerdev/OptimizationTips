### The original: one request at a time

This is how most of us write our first async code, and it's not *wrong*: `await` releases the thread while the request is in flight, so a web server can serve other users meanwhile. Nothing is blocked.

But look at it from the point of view of **this** request. The loop can't move on until `await` hands back a result, so the timeline is:

```
send #1 ... wait 20 ms ... receive #1
                                     send #2 ... wait 20 ms ... receive #2
                                                                          send #3 ...
```

The API can handle 6 requests at once, and we're using one. The other five connections sit idle for the entire run.

### The math

At the default size (60 user IDs) that's 60 × 20 ms ≈ **1.2 seconds** of almost pure waiting. The CPU does almost nothing; the time is all network latency, stacked end to end. Double the comments and the wait doubles.

And look at the console after you press **Run**: `API calls: 60`. Only 15 of those IDs are unique, so 45 of the calls ask for a profile we already asked for.

> **Spot it in code review:** an `await` inside a `foreach`/`for` loop where an iteration doesn't use the result of the previous one. Ask: "could these run at the same time?"

Because this level takes over a second, **Benchmark** runs it only once. Press **Run** to see the timing, then move on to level 2.
