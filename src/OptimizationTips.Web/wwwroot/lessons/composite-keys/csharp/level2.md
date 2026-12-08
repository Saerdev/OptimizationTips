### Use the pair itself as the key

C# already has a type for "two values together": the **ValueTuple**.

```csharp
var unitsSold = new Dictionary<(int StoreId, int ProductId), int>();
var key = (sale.StoreId, sale.ProductId);
```

A `ValueTuple` is a **struct**. Creating one just puts two ints next to each other; there's no formatting and no heap allocation, and the dictionary stores the key inline in its own entry array. Tuples also get equality and hashing for free: two tuples are equal when all their fields are equal, and the hash code is built from the fields' hash codes with `HashCode.Combine`.

The field names (`StoreId`, `ProductId`) are optional and exist only at compile time, but they make the code (and `unitsSold.Keys`) much easier to read.

### One lookup instead of two

While we're in this loop, we also stop hashing the key twice:

```csharp
ref int units = ref CollectionsMarshal.GetValueRefOrAddDefault(unitsSold, key, out _);
units += sale.Quantity;
```

`GetValueRefOrAddDefault` finds the entry (adding a `0` if it's new) and returns a **reference** to the value inside the dictionary, so we can read and update it without a second lookup. It's an advanced API: don't hold on to the `ref` after adding other keys, because a resize moves the entries. For everyday code `TryGetValue` followed by an assignment is fine; in a hot loop the saved lookup is worth it.

| | Per sale |
|---|---|
| Level 1 | format 2 ints, allocate a string, hash + compare it twice |
| Level 2 | combine 2 ints into a hash, compare 2 ints, once |

### A record struct works too

If the key is used in more than one place, give it a name:

```csharp
public readonly record struct StoreProduct(int StoreId, int ProductId);
var unitsSold = new Dictionary<StoreProduct, int>();
```

A `record struct` gets the same compiler-generated `Equals` and `GetHashCode` as a tuple, and it performs the same. Make sure it's a record **struct**: a plain `record` (or the old `Tuple<int, int>` class) is a heap object, and you'd be allocating one per sale again.
