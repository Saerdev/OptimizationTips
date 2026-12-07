### One pass with `RemoveAll`

`List<T>.RemoveAll(predicate)` removes every matching item in a **single pass**. It's worth knowing how, because the same idea works anywhere: two positions moving through the same array.

```csharp
int write = 0;
for (int read = 0; read < count; read++)
{
    if (!match(items[read]))
        items[write++] = items[read];  // keep it: copy it down to its final slot
}
// everything from `write` to the end is leftover: clear it and set Count = write
```

- `read` visits every item once.
- `write` marks where the next kept item belongs. Each kept order moves **at most once**, straight to its final position, instead of shuffling one slot left for every cancelled order before it.
- At the end the tail is cleared in one go (so the garbage collector can reclaim the removed orders) and the count is updated.

At 20,000 orders that's 20,000 predicate calls and about 15,000 copies. Compare that with the tens of millions of operations in level 1. It's **O(n)**: double the list, double the time.

It's also the shortest version, and it says exactly what you mean.

### Gotchas

- The order of the remaining items is preserved, which matters here (the checksum in the output would catch it otherwise).
- The predicate must not modify the list.
- If you don't need to change the list **in place**, `orders.Where(o => !o.IsCancelled).ToList()` is also O(n) and arguably clearer. It allocates a new list, which is fine unless other code holds a reference to the old one, which is exactly the situation in this ticket.
