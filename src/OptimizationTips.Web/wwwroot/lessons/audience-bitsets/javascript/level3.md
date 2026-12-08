### Dense ids: the user id is the index

A `Set` is built for values that could be anything: numbers, strings, objects. Ours are user ids from 1 to `userCount`, and every segment draws from that same range. When the keys are **dense and bounded** like that, you don't need hashing at all: make a typed array with one slot per user and use the id as the index.

```js
const flags = new Uint8Array(data.userCount + 1);   // slot 0 unused, ids start at 1
for (const userId of segment.userIds) flags[userId] = 1;
```

"Is user 48,213 in this segment?" is now `isMember[s][48213]`: one memory read. No hashing, no slot search, no comparison. The walk is the same as level 2 (smallest segment first, stop at the first miss); only the check got cheaper.

| | One membership check | Memory for 16 segments |
|---|---|---|
| Level 2 | hash, find the slot, compare | many MB of `Set` entries |
| Level 3 | one typed-array read | 1 byte per *user*, 4.8 MB |

A `Uint8Array` starts zero-filled and never holds anything but small integers, so the engine can read it with a single machine instruction. It's also much smaller, so more of it stays in the CPU cache while we jump around. The work is the same shape as level 2, plus one zeroed slot per user (*u*) for each segment: **O(u + s + c·m)**, with a much smaller constant.

Sorting the campaign's segment indexes uses `slice()` first: `sort()` works in place, and the harness's data shouldn't change under the next run.

### What's still wasted

Each flag is a whole byte that stores one bit of information, and we still look at users **one at a time**: about 21,000 per campaign, each with a branch the CPU can't predict. The next level fixes both at once.
