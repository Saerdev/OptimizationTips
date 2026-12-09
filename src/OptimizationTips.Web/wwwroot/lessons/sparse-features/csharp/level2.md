### Store only the words that occur

A zero contributes nothing to a dot product, so don't store it. A `Dictionary<int, float>` from term id to count holds exactly the words in the ticket:

```csharp
var features = new Dictionary<int, float>();
foreach (int word in corpus.Documents[d])
    features[word] = features.GetValueOrDefault(word) + 1;
```

Scoring walks the dictionary instead of the vocabulary. For each word that occurs, it adds `count × weight` to each of the 8 queue scores:

```csharp
foreach (var (term, count) in features)
    for (int c = 0; c < classes; c++)
        scores[c] += count * corpus.Weights[c][term];
```

The words that *don't* occur are never touched: their contribution was zero anyway. The scores are exactly the same as level 1's (the weights are stored in steps of 1/256, so every sum is exact in a float in any order).

### From O(d · V · c) to O(d · t · c)

| | Multiply-adds per ticket | Memory per ticket |
|---|---|---|
| Level 1, dense | 400,000 | 200 KB array |
| Level 2, dictionary | ~1,350 | a dictionary of ~170 entries |

The work no longer depends on the vocabulary at all. Grow it to 500,000 words and level 2 doesn't notice; level 1 would get ten times slower. At the default size it's about **5 ms**, roughly **30× faster**.

Why only 30× when the arithmetic shrank 300×? Because the dictionary has costs of its own, and they're now most of the time:

- **Hashing.** Every word of the ticket (220 of them) is a hash lookup and an update: compute the hash, find the bucket, compare the key. That's tens of nanoseconds, versus about one for an array write.
- **Allocation.** A new dictionary per ticket, which grows (and copies itself) a few times while it fills: several small arrays per ticket.
- **Scattered reads of the weights.** Each word reads `Weights[c][term]` for 8 different arrays, at a random place in each.

A dictionary is a fine sparse representation when you need to build up or update a vector one entry at a time. For reading a whole batch of fixed vectors, there's a format with no hashing at all.
