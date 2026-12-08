### Pack both IDs into one number

The tuple is cheap, but it's still two fields to combine into a hash and two fields to compare. If we know the IDs are small, we can turn the pair into **one int** that's unique for every pair:

```csharp
static int PackKey(int storeId, int productId) =>
    (storeId - 1) * Catalog.ProductCount + (productId - 1);
```

Think of a grid with one row per store and `ProductCount` (500) columns: the key is the cell number. Store 1 gets keys 0–499, store 2 gets 500–999, and so on. Two different pairs can never land on the same number, because `productId - 1` is always less than the row width.

`Dictionary<int, int>` is about the cheapest dictionary .NET has: an `int`'s hash code is the value itself, and checking a key is a single comparison. The code is identical to level 2 apart from the key type.

### The packing trap: `<< 32` into a long

The textbook way to pack two ints is to shift one into the top half of a `long`:

```csharp
long key = (long)storeId << 32 | (uint)productId;   // unique, but...
```

The key is unique, but `long.GetHashCode()` folds a long into an int by XOR-ing its two halves together, which here is just `storeId ^ productId`. With stores up to 20 and products up to 500, all 10,000 keys share at most **512 different hash codes**. Around 20 keys pile into each bucket, and every lookup walks a chain comparing keys one by one. Measured on this lesson's data, that version is nearly as slow as the **string** keys from level 1.

The lesson: a dictionary is only as fast as its hash codes are spread out. If you pack keys yourself, check that the packed value's hash actually varies, or stick with the tuple, whose `HashCode.Combine` mixes the fields properly.

### When not to pack

Packing needs a **known, fixed range** for the inner ID. If product IDs can exceed 500 tomorrow, `PackKey` silently produces collisions (store 1 / product 501 becomes the same key as store 2 / product 1). Guard it, or use a width you can promise, or use the tuple. Correctness first: level 2 is a perfectly good place to stop.
