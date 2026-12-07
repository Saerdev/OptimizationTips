### The original: a search and a shift for every removal

You can't call `orders.Remove` inside `foreach (var order in orders)`: the enumerator notices the list changed and throws `InvalidOperationException`. So the usual workaround is to loop over a copy (`orders.ToList()`) and remove from the original. It works, and it reads well.

The cost hides in `orders.Remove(order)`. A `List<T>` is an array under the hood, and `Remove` does two things:

1. **Search.** It walks the list from index 0, calling `Equals` on each item until it finds the order. `Order` is a class without its own `Equals`, so this is a reference comparison, but it is still one virtual call per item checked.
2. **Shift.** It closes the gap by moving every item after it one slot to the left.

Between them, the search and the shift touch nearly the whole list, on *every* removal:

```csharp
foreach (var order in copy)                          // n times...
{
    if (!order.IsCancelled) continue;
    int i = 0;
    while (!orders[i].Equals(order)) i++;            // search: walk up to it
    for (int j = i; j < orders.Count - 1; j++)       // shift: move the rest left
        orders[j] = orders[j + 1];
}
```

At the default size (20,000 orders, about 5,000 of them cancelled) that's roughly **37 million** `Equals` calls plus about **50 million** items shifted, to throw away 5,000 orders. Add the `ToList()` copy of all 20,000 references for good measure.

### Why it gets worse so fast

Double the orders and you double both the number of removals and the length of each search and shift, so the time roughly **quadruples**. Try the 40,000 size.

> **Spot it in code review:** `Remove`, `RemoveAt`, `Insert` or `IndexOf` on a `List<T>` inside a loop over that same list (or a copy of it), when the list can be large.

Press **Run** to see the timing, then move on to level 2.
