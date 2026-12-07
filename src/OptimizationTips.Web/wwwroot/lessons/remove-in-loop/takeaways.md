## Takeaways

- **A list is one contiguous block of slots.** Removing from the middle has to close the gap, so every item after it moves one slot to the left. That's O(n) per removal, however short the line of code is.
- **Removing by value adds a search on top.** `List.Remove(item)` and `indexOf` + `splice` first walk the list from the start to find the item, comparing as they go.
- **Many removals in a loop are O(n²).** With a quarter of 20,000 items cancelled, that's 5,000 removals, each touching thousands of items.
- **Compact in one pass instead.** Keep a read position and a write position: copy each item you keep to the write position, then cut off the tail. `List.RemoveAll(predicate)` does exactly this in C#; in JavaScript you write the loop yourself or use `filter`.
- **If you don't need to modify the list in place, build a new one.** `Where(...).ToList()` or `filter(...)` is also O(n) and is usually the clearest code.

### When *not* to bother

If the list is small (a shopping cart, a handful of settings) or you remove only one or two items, a plain `Remove` or `splice` is perfectly fine and clearer. And if you remove from the *front* of a collection all the time, you probably want a different data structure, like a `Queue<T>` or `LinkedList<T>`, rather than a smarter loop.
