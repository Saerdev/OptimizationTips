### The original: a dot product per output

For every output `C[i, j]`, the code walks along row `i` of A and down column `j` of B, multiplying and adding. With **n** tokens, **k** = 1,024 inputs and **m** = 4,096 outputs, that's n × k × m multiply-adds: 134 million at the default size of 32 tokens. Any order of the loops does exactly that many, so the amount of arithmetic isn't the problem. The problem is the innermost line:

```csharp
sum += a[i, k] * b[k, j];
```

It has two separate costs: where in memory it reads, and what each `[,]` read costs.

### How memory reaches the CPU

The CPU never fetches a single number. It fetches a **cache line**: 64 bytes, which is 8 doubles that sit next to each other in memory. Once one is loaded, reading the other 7 is almost free. The hardware **prefetcher** also notices a steady forward walk and starts loading the following lines before you ask for them. Reading something far away means a new line, which comes from a slower cache (or from RAM) and costs anywhere from a few to a few hundred cycles.

How far apart two consecutive reads are is called the **stride**. C# stores a `double[,]` row by row in one block of memory, so walking along a row has a stride of 8 bytes: perfect.

Now look at B in the inner loop. `k` changes, so every step goes to a *different row* of B: `b[0, j]`, `b[1, j]`, `b[2, j]`... Each row is 4,096 doubles, so those values are **32 KB apart**. Every single multiply touches a new cache line and uses 8 of its 64 bytes.

| | Inner loop reads | Stride | Useful bytes per cache line |
|---|---|---|---|
| Row `i` of A | `a[i, 0]`, `a[i, 1]`, ... | 8 bytes | 64 of 64 |
| Column `j` of B | `b[0, j]`, `b[1, j]`, ... | 32 KB | 8 of 64 |

The other 7 values on each line belong to the next 7 outputs, `j+1` to `j+7`. They'd be useful if the line were still in the fast cache when we get there. But in between, we've touched 1,023 other lines of B. And because the stride is an exact multiple of 4 KB, all those lines compete for the same few slots of the L1 cache, which can only hold a dozen of them. So the line is gone and gets fetched again, for every `j`.

### What a `[,]` index costs

`a[i, k]` looks like one memory read, but it is several instructions:

1. Check `i` against the number of rows.
2. Check `k` against the number of columns.
3. Compute the address: start + (i × columns + k) × 8.
4. Load the value.

A `[,]` array is the general multi-dimensional kind, so the JIT does less for it than for a plain `double[]` or a `Span<double>`, whose bounds checks it can often remove from a loop.

- **Natively**, this overhead mostly hides behind the cache misses.
- **In the browser**, every instruction goes through the WebAssembly interpreter, so instruction count is what you pay for. There, a `[,]` access costs several times as much as indexing a row you already hold.

So level 1 pays twice per multiply-add: a cache miss for the column walk, plus index arithmetic and two bounds checks for each of its two `[,]` reads.

### What it adds up to

At 32 tokens, level 1 takes about **260–290 ms** natively: roughly **2 ns per multiply-add**, about a dozen CPU cycles for one multiplication and one addition. The core can do several of those *per cycle*. It spends nearly all its time waiting for memory and on bookkeeping.

Every level in this lesson gives exactly the same answer. The test data uses small whole numbers (as quantized models do), so every sum is exact whatever order we add in. With arbitrary doubles, reordering the additions would change the last bit or two of the results. That's also why NumPy can print slightly different numbers on two machines.

> **Spot it in code review:** an inner loop whose changing index is the *first* subscript of a 2D array (`b[k, j]` with `k` changing fastest). In row-major memory, the last index should change fastest. And a hot loop full of `[,]` indexing is worth a second look even when the order is right.

Press **Run** to see the timing, then move on to level 2.
