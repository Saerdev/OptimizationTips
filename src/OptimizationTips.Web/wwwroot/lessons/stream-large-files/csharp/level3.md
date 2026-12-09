### Chunks of bytes into one buffer, parsed in place

Level 2 still turns every line into seven heap objects, and before that the `StreamReader` decodes every byte into a UTF-16 character. We only need two fields from each line, and both can be read where they are, as bytes. So this level skips the reader: it asks the stream for **big chunks** of bytes into one buffer it reuses for the whole file, and parses each line inside that buffer:

```csharp
var buffer = new byte[64 * 1024];                // 64 KB, allocated once
int read = file.Read(buffer, filled, buffer.Length - filled);
while ((newline = buffer.AsSpan(start, filled - start).IndexOf((byte)'\n')) >= 0)
{
    int end = start + newline;                   // the line is buffer[start..end): no copy
    Add(buffer, start, end, meters, byShape);
    start = end + 1;
}
```

Every character in the export is plain ASCII (digits, letters, `-`, `,`, `:`), and in UTF-8 an ASCII character is the same single byte. A byte `'\n'` is always a newline and a byte `','` is always a comma, even in a file with accented names somewhere, because the bytes of a multi-byte UTF-8 character are never below 128. So the bytes can be scanned directly. `IndexOf` on a span of bytes is one of the most optimized loops in .NET: it checks many bytes per instruction.

### The bookkeeping streaming needs

A chunk boundary almost never falls on a line boundary, so the last line in the buffer is usually cut in half. The loop moves the unfinished part to the front of the buffer and asks the stream to fill the rest on the next call. Two edge cases are easy to forget and are handled explicitly:

- **The last line may have no `'\n'`.** When `Read` returns 0, whatever is left in the buffer is a line too.
- **A line longer than the buffer** would never complete, so it's an error rather than an infinite loop.

`ReadLine` did all of this for us in level 2, which is a good reason to stay there unless you've measured that you need more.

### Parsing the fields in place

Both fields we need are at the end of the line, so `Add` reads it **backwards**: the quantity is the digits after the last comma, accumulated right to left into a `long`; then it steps back over the region to its comma, and over the meter to the comma before that. The timestamp and the account are never touched.

**Meters become small numbers.** There are only eight meters, so there's no need to hash a name on every line. Each meter gets an index in a list the first time it appears. To find it again, the loop looks at the name's **length and first byte**, which pick a slot in a small `int[]` holding the index; then it checks the name's bytes, packed into one `ulong` while stepping over them, against that meter's. One array read and one number comparison per line. Two meters that happen to share a length and a first letter, or a new meter, take a slow path that compares the bytes in full. Only at the very end does each meter's name become a string: **8 strings for the whole file**.

| At 150,000 lines | Level 2 | Level 3 |
|---|---|---|
| Bytes decoded into characters | all 8.1 million | none |
| Heap objects per line | 7 (line, array, 5 fields) | 0 |
| Allocated in total | ~63 MB | ~0.1 MB (the buffer and the meter table) |
| Finding the meter | hash a string, compare it | an array read and a number comparison |
| Bytes touched per line | all ~54, more than once | the newline scan, then the last ~25 |

Memory is flat *and* there's almost no garbage. Natively this level runs in about 3 ms, roughly 30–50× faster than the original (level 1's time swings with the GC); most of what's left is the newline scan, which has to look at every byte.

### The trade-offs

This is more code, and it **trusts the format**: five comma-separated fields, the quantity last, digits only, a meter name that's the same bytes every time. A quoted field with a comma in it, or a new column added at the end, would be misread. The parser rejects what it can (a missing comma, a non-digit quantity, a number too long for a `long`) with an exception that shows the line. For a format you don't control, use a real CSV library; the good ones stream, and the fastest ones parse UTF-8 bytes just like this.
