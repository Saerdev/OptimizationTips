### A bitset per segment: 32 users per operation

Level 3's `Uint8Array` spends a byte on a yes/no answer. Pack those answers into **bits** instead: user N is bit N. JavaScript's bitwise operators work on 32-bit integers, so a `Uint32Array` holds 32 users per element.

```js
bits[userId >>> 5] |= 1 << (userId & 31);   // user 48,213 → word 1,506, bit 21
```

`userId >>> 5` is `Math.floor(userId / 32)` and `userId & 31` is `userId % 32`, without any floating-point math. That's a **bitset**: 300,000 users in 9,376 words, 37.5 KB per segment, 600 KB for all 16.

Now look at what an audience is. A user is in the campaign when their bit is set in segment A **and** in segment B **and** in segment C. That's exactly what `&` does, to 32 bits at once:

```js
audience[w] &= bits[w];    // 32 users checked in one operation
```

So a campaign becomes: copy the first segment's words (`audience.set(...)`), `&` in the middle segments word by word, then `&` in the last one and count the 1 bits that survive, **in the same loop**, so the words are only read once more.

### Counting bits without a loop

JavaScript has no built-in popcount, but there's a classic trick that counts all 32 bits in a handful of operations. `popCount` adds neighbouring bits in pairs (`0x55555555` is `0101...`), then the pairs into 4-bit groups (`0x33333333`), then into bytes (`0x0f0f0f0f`). Finally `Math.imul(x, 0x01010101)` adds the four byte counts into the top byte, and `>>> 24` reads it out. `Math.imul` does a true 32-bit integer multiply; a plain `*` could lose the low bits in floating point.

It's safe to pass the result of `&`, which is a *signed* 32-bit number: every step uses `>>>` or a mask, so the sign bit is just another bit.

| | Work per campaign (300,000 users) |
|---|---|
| Level 1 | build 2 or 3 `Set`s (~128,000 inserts), then ~70,000 callbacks |
| Level 2 | walk the smallest segment (~21,000 users), 1 to 3 `has` calls each |
| Level 3 | walk the smallest segment, 1 to 3 typed-array reads each |
| Level 4 | one copy + ~9,400 word ANDs + 9,376 AND-and-`popCount`s, no branches per user |

The loops are straight lines over typed arrays, in order. And the cost no longer depends on how big the segments are: "Has the mobile app" (180,000 users) costs exactly the same as "Beta tester" (3,000). Each campaign costs *u*/32 words per segment: **O(s + c·u/32)**.

Same answer as level 1, a small fraction of the time: in Chrome, the whole job takes a few hundredths of a second instead of several seconds. Press **Benchmark** to compare all four.

### Know when this trick is wrong

A bitset's size comes from the **largest id**, not from the number of members. Ids 1 to 300,000 cost 37.5 KB per segment, even for a segment with 10 users in it. With ids in the billions, or UUIDs, the bitset would be mostly zeros, or impossible. Then use sorted id arrays (or level 2), map ids to dense positions first, or use a **roaring bitmap** library, which stores each block of 65,536 ids as a small sorted array when it's sparse and as a bitset when it's dense. And if there's only one query, building any index might cost more than it saves: measure.
