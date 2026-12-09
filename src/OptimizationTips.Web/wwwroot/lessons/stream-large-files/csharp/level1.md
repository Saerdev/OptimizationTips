### The original: ReadToEnd, Split, a record per line, then GroupBy

The code is short and reads like the task: get the text, cut it into lines, cut each line into fields, make a typed `UsageRecord`, group by meter and sum. Every step is a standard library call, and each one is correct.

The trouble is what each step keeps alive. At the default size the export is **150,000 lines, 8.1 million characters** (about 54 per line), so the file is about 8.1 MB of UTF-8 on disk.

### Counting the memory

.NET strings are UTF-16, two bytes per character, plus a header of about 22 bytes. So:

| Step | What it creates | Roughly |
|---|---|---|
| `ReadToEnd()` | a `StringBuilder` of chunks while reading, then one 8.1M-character string | 16 MB, plus 16 MB while copying |
| `Split('\n')` | 150,000 line strings and a 1.2 MB array | 19 MB |
| `line.Split(',')` | 5 field strings and an array, per line | 41 MB |
| `new UsageRecord` | a parsed `DateTime` and a record per line, in a `List` | 8 MB, plus the list's arrays |
| `GroupBy` | a lookup holding a reference to every record | ~2 MB |

That's about **105 MB allocated** (we measured 115 MB) to produce eight totals. Worse is how much of it is alive at the same time. When the `foreach` finishes, the whole text, every line string, every record and the three field strings each record keeps are all still reachable: we measured about **68 MB live** for an 8.1 MB file, roughly **8×** the file size. Every record even holds its own copy of the string `"compute"`.

Scale that up and you have the ticket: a 2 GB export would need around 17 GB. The job doesn't get slower gradually; it falls over.

### Why it's slow, too

Allocating is cheap, but the GC runs every few megabytes, and each run has to find and copy everything that's still alive. Because the line array and the record list keep almost everything alive, objects survive collection after collection and get promoted to generation 1 and then 2, and the collector ends up doing full (gen 2) collections over a heap of hundreds of megabytes. A large share of this level's time is spent in the GC rather than in parsing, and it grows faster than the file: the bigger the heap of survivors, the longer every collection takes.

> **Spot it in code review:** `ReadToEnd`, `File.ReadAllText`, `File.ReadAllLines` or `.ToList()` on the input of a job whose input grows with the business. Ask: "how big can this file get, and does the answer need all of it at once?"

Press **Run** to see the timing, then move on to level 2.
