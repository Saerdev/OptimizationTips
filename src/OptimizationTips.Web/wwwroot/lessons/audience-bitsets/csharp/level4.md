### A bitset per segment: 64 users per instruction

Level 3's `bool[]` spends a byte on a yes/no answer. Pack those answers into **bits** instead: user N is bit N, and one `ulong` holds 64 users.

```csharp
bits[userId / 64] |= 1UL << (userId % 64);   // user 48,213 → word 753, bit 21
```

That's a **bitset**: 50,000 users in 782 words, about 6 KB per segment, 100 KB for all 16. The whole thing fits in the CPU's cache.

Now look at what an audience is. A user is in the campaign when their bit is set in segment A **and** in segment B **and** in segment C. That's exactly what the `&` operator does, to 64 bits at once:

```csharp
audience[w] &= bits[w];    // 64 users checked in one instruction
```

So a campaign becomes: copy the first segment's words, `&` in each other segment word by word, then count the 1 bits that are left. `BitOperations.PopCount` compiles to the CPU's `POPCNT` instruction, which counts all 64 bits of a word in one go.

| | Work per campaign (50,000 users) |
|---|---|
| Level 1 | build 2 or 3 hash sets (~20,000 inserts), then ~12,000 lookups |
| Level 2 | walk the smallest segment (~3,300 users), 1 to 3 hash lookups each |
| Level 3 | walk the smallest segment, 1 to 3 array reads each |
| Level 4 | one copy + ~1,600 word ANDs + 782 `PopCount`s, no branches per user |

The inner loops are straight lines over arrays, in order: no hashing, no `if` per user, nothing the CPU has to guess. And the cost no longer depends on how big the segments are. "Has the mobile app" (30,000 users) costs exactly the same as "Beta tester" (500): 782 words.

Building the bitsets is the same 163,000 writes as level 3, into 8× less memory. Each campaign now costs *u*/64 words per segment, whatever the segment sizes: **O(s + c·u/64)**. Natively, the whole job (building the bitsets *and* all 1,200 campaigns) takes about as long as level 1 spends on two campaigns. Press **Benchmark** to compare all four.

### Know when this trick is wrong

A bitset's size comes from the **largest ID**, not from the number of members. IDs 1 to 50,000 cost about 6 KB per segment, even for a segment with 10 users in it. With 64-bit IDs, or IDs that start at 2,000,000,000 after a migration, the bitset would be mostly zeros, gigabytes of them. Then use sorted ID arrays (or level 2), map IDs to dense positions first, or use a **roaring bitmap**, which stores each block of 65,536 IDs as a small sorted array when it's sparse and as a bitset when it's dense. And if there's only one query, building any index might cost more than it saves: measure.
