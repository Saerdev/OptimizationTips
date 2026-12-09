### How the reference does it

The reference parses each line with spans and counts it straight into a flat `int[]` table of zone × minute. Then one pass per zone keeps a running 30-minute sum and a 20-slot top list. Pooling groups the completed trips by route, sorts each route's times and sweeps. At the default 20,000 requests it takes about **1 ms** natively against about **110 ms** for the starting code (about 100×), and in the browser about **90 ms** against **8–9 s**.

Here are the fixes, with how much work each section does in the starting code at the default size. Which one dominates depends on the runtime (the browser punishes allocations and method calls more than native .NET does), so time the sections yourself before you trust any ranking.

| Section | Work in the starting code | Fix | Unit |
|---|---|---|---|
| 5. Pooling | a few million pair checks | group by route, sort, sweep | sort and sweep |
| 3. Rolling demand | about 1.7 million formatted keys | flat table + running sum | packed keys, sliding window |
| 1. Zone codes | 40,000 list searches | a dictionary built once | build the index once |
| 1. Everything else in parsing | 160,000 strings and arrays, 20,000 objects | spans, no `Trip` objects | allocation pressure |
| 2. Per-minute counts | 20,000 formatted keys | the same flat table | packed keys |
| 4. Top 20 | a partial sort of 57,600 points | a 20-slot buffer | top k |

**1. Pooling: sort, then sweep.** The starting code checks every pair of completed trips from the same pickup zone: a few hundred trips per zone, so tens of thousands of pairs per zone and a few million in all, to find a few hundred that match. Pulling each zone's trips out with `Where` is another 40 scans of the whole list. The reference puts the completed trips in two columns (route = pickup × zone count + drop-off, and time), groups them by route with a counting sort (count per route, running totals, drop each time into its route's slice), and sorts each route's handful of times. In a sorted route, the trips within two minutes of trip `i` are the ones right after it, so a second index `end` that only moves forward counts them: `end − i − 1` pairs for each trip. A single `Array.Sort` of packed `(route, time)` longs and the same sweep works too, a little slower.

**2. Rolling demand: a flat table and a running sum.** For each of the 57,600 (zone, minute) points the starting code adds up 30 minutes, and each minute is a dictionary lookup with a freshly formatted `"17|1043"` key: about 1.7 million strings built and hashed. There are two separate problems here, and either fix alone gets most of the way:

- **Replace the string key with an index** (`zone * 1440 + minute` into an `int[]`) and the same 30-minute loop is cheap.
- **Keep a running sum** (add the minute entering the window, subtract the one leaving) with the string keys still in place, and it builds 30× fewer strings.

Both together make it almost free. The reference also stops creating a `DemandPoint` object per point: it only needs the peak, the surge count and the top 20, all of which it can update as it goes.

**3. Zone codes: build the index once.** `zones.FindIndex(z => z.Code == code)` walks up to 40 zones, twice per line: about 800,000 string comparisons and a delegate call for each. The reference builds a dictionary from code to index before the loop. It packs each short code into a `ulong` (four 16-bit chars), so the lookup hashes a number and the parser never has to cut out a substring.

**4. Parsing without allocating.** `Split(',')` creates 8 objects per line (7 strings and the array), 160,000 in all, plus a `Trip` per line, and `TimeSpan.ParseExact` is general-purpose. The reference reads the line as a span: the time is six digits at fixed positions, the fare is a short digit loop, and the status is a `SequenceEqual`. The trip id and the driver are skipped without being copied, because the report never uses them.

**5. Per-minute counts in the table.** The same flat table from fix 2 replaces the `Dictionary<string, int>`: 20,000 formatted keys become 20,000 `table[i]++`.

**6. The top 20.** This one barely mattered: `.NET`'s `OrderBy(...).Take(20)` doesn't sort everything, it does a partial sort, so it was never the problem. The reference keeps a 20-slot sorted buffer (each new moment usually fails the "better than the 20th?" check), mainly because it no longer has a list of all the points to sort. It compares with the same three keys, so ties come out in the same order.

### Things that didn't need fixing

The report text is 40 zone lines and 20 moments, built once with a `StringBuilder`. Building the zone dictionary is 40 adds. The 20-slot buffer could be a heap, but with 20 slots and almost every candidate rejected at the first comparison, there's nothing left to win.
