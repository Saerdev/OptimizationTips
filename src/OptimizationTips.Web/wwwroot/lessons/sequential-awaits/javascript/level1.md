### The original: one request at a time

`for...of` with `await` inside reads like synchronous code, which is exactly why people like it. And the page doesn't freeze: while a request is in flight, the event loop is free to handle clicks and render.

But *this function* is stuck. Each `await` suspends the loop until that one promise settles, so the next `getUser` isn't even **called** until the previous response arrives:

```
getUser(#1) ... 20 ms ... done
                              getUser(#2) ... 20 ms ... done
                                                            getUser(#3) ...
```

The API (like the browser itself, with its ~6 connections per host) could carry 6 requests at once. We use one.

### The math

At the default size, 60 IDs × 20 ms ≈ **1.2 seconds**, nearly all of it waiting. The JavaScript itself takes microseconds. Twice the comments, twice the spinner.

Check the console after **Run**: `API calls: 60`, even though only 15 of the IDs are unique.

> **Spot it in code review:** `await` inside `for`, `for...of` or `while`, where one iteration doesn't need the previous one's result. Also watch for `forEach(async (x) => { await ... })`: that one is the *opposite* bug. `forEach` ignores the returned promises, so nothing waits for them at all, and errors go unhandled.

Because this level takes over a second, **Benchmark** runs it only once. Press **Run** to see the timing, then move on to level 2.
