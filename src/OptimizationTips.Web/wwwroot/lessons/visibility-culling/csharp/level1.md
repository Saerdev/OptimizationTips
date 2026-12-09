### The original: test every sprite, sort the visible ones with LINQ

```csharp
sprites.Where(s => s.Bounds.Intersects(view))
       .OrderBy(s => s.Layer).ThenBy(s => s.Bounds.Bottom).ThenBy(s => s.Id)
       .ToList();
```

One statement, and it says exactly what the renderer wants. It does two kinds of work every frame.

**Testing everything.** `Where` calls the lambda for all **100,000** sprites: a delegate call, a property read that copies the `Rect` out of a heap object scattered somewhere in memory, and four comparisons. About 530 of them pass. The other 99,470 tests answer "no" every frame, and most of them answer "no" for the whole game: a house on the far side of the map was never going to be on screen this second.

**Sorting what's left, from scratch.** `OrderBy` / `ThenBy` / `ThenBy` copies the visible sprites into a buffer, extracts the three keys of each into separate key arrays, sorts an index map with a comparer that checks up to three keys, and then copies the result into a new `List`. That's O(v log v) for v visible sprites, plus several allocations per frame. And the scenery's order never changes: the same 530 sprites, in the same order, are sorted again on the next frame.

| Per frame, at 100,000 sprites | |
|---|---|
| Bounds tests | 100,000 |
| Sprites on screen | ≈ 530 on average, 1,396 at most (zoomed out) |
| Sorted from scratch | all of them |
| Time natively | ≈ 0.6 ms |

Here **f** is frames, **n** the sprites in the level and **v** the visible ones, so the run is **O(f·(n + v log v))**. The cost grows with the size of the **map**, not with what's on screen: a level twice as big costs twice as much per frame, even though the screen looks the same. Try the 250,000 size.

### In frames

0.6 ms natively sounds fine. But the browser's WebAssembly interpreter is many times slower than a native build, and so is the weakest hardware you ship on: here this one line takes a large slice of the 16.6 ms frame, for a list of a few hundred sprites. And the real game culls more than sprites: lights, particle emitters, sounds and AI all ask "is this near the camera?".

> **Spot it in code review:** a per-frame loop over every object in the level (`Where`, `foreach`) to find the few near the camera or the player; a sort, every frame, of data that never changes order.

Press **Run** to see the timing, then move on to level 2.
