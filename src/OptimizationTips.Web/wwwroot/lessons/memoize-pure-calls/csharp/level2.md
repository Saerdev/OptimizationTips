### Memoize: remember each answer in a dictionary

```csharp
var cache = new Dictionary<string, long>();
...
string key = $"{line.Zone}|{bracket}|{line.Service}";
if (!cache.TryGetValue(key, out long cents))
{
    cents = rates.QuoteCents(line.Zone, bracket, line.Service);
    cache.Add(key, cents);
}
```

The first time a combination appears, we ask the engine and store the answer. Every later line with the same combination gets it from the dictionary. That's **memoization**: a cache in front of a pure function, keyed by its arguments.

| At 50,000 cart lines | Level 1 | Level 2 |
|---|---|---|
| Engine calls | 50,000 | **652** |
| Dictionary lookups | 0 | 50,000 |
| Key strings built | 0 | 50,000 |

The console now shows `Rate engine calls: 652`. Each of those calls still costs the same, but there are 77 times fewer of them.

### Where the cache lives matters

The cache is a local variable: it lives for **one run of the job**, with one rate card. That's deliberate. The next run gets a new rate card and a new, empty cache, so a stale price can never leak from the old card into the new one. Had we made it a `static` dictionary "to share it between runs", the first price ever computed for each combination would stay forever, and the next rate change would silently do nothing. Tie a cache's lifetime to the lifetime of the data it was computed from.

### The key is now the expensive part

Look at what each line does to find its answer: string interpolation formats an `int`, another `int` and an enum name into a new string like `"3|12|Standard"`, then the dictionary hashes all of its characters and compares them with the stored key. That's 50,000 short-lived strings (about 2.5 MB of garbage) and 50,000 string hashes, to look up one of 652 values.

String keys are also fragile: `"3|12|Standard"` and `"3|12|standard"` are different keys, and two parts that contain the separator can produce the same string. A tuple `(int, int, ServiceLevel)` key would avoid both problems and allocate nothing. Level 3 goes one step further.
