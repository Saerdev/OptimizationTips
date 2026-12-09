### Read a line, add it, forget it

The fix for the memory is a change of shape, not of parsing. Instead of *read everything, then process everything*, the loop now does *read one line, process it, move on*:

```csharp
string line;
while ((line = reader.ReadLine()) != null)
{
    var fields = line.Split(',');
    // find the meter's running total and add the quantity
}
```

The totals are updated as each line goes by, in a `Dictionary<string, Running>` with one small object per meter. There's no list of records and no `GroupBy`, because the only thing we ever needed from a record was its contribution to a total. Without a record to fill in, there's also no reason to parse the timestamp into a `DateTime`: only the meter and the quantity are read.

### What's alive now

At any moment the job holds the `StreamReader`'s buffers (a few KB), **one** line and its five fields, and a dictionary with eight entries. That's it. Memory no longer depends on the size of the file: a 2 GB export runs in the same few kilobytes as a 2 MB one. This is what **streaming** means: the input flows through, and you keep only the answer.

| At 150,000 lines | Level 1 | Level 2 |
|---|---|---|
| Allocated in total | ~115 MB | ~63 MB |
| Alive at the peak | ~68 MB | a few KB |
| Grows with the file? | yes, ~8× its size | no |

### Why it's faster even though it still allocates

Level 2 still creates a line string, an array and five field strings for every line: 63 MB in total. But all of it dies before the next line is read. A generation-0 collection only has to copy what is still alive, and here that is almost nothing, so each collection is nearly free. **Garbage that dies young is cheap; it's the survivors that cost.** The same allocations in level 1 were slow because everything survived.

### What it costs

Almost nothing. The code is as short as before, and it's arguably clearer about what the job produces. What you give up is a second look: if you later need the records again (say, for a per-account breakdown), you either compute that in the same pass or read the file again. For a file, reading it twice is usually cheaper than holding it.

Level 2 is still doing work it doesn't need, though: `Split` still copies the timestamp, the account and the region into strings on every line, only to drop them, and the `StreamReader` decodes every byte of the file into a UTF-16 character first, though we only look at about 25 of the 54 per line. Level 3 stops creating strings altogether, and stops decoding.
