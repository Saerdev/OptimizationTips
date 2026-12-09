### Pack the key into an array index

Every part of the key is a small integer with a known range: zone 1–12, bracket 1–14, service 0–3. So every possible key can be numbered, like digits in a mixed-base number:

```csharp
int slot = ((line.Zone - 1) * RateEngine.Brackets + (bracket - 1)) * Services + (int)line.Service;
```

Zone 3, bracket 12, Standard (1) becomes `(2 × 14 + 11) × 4 + 1 = 157`. Different keys always get different slots, and the largest slot is 671. So the cache doesn't need hashing at all: it's a `long[672]`, about 5 KB, filled with a "not quoted yet" marker (`-1`, which no price can be) and filled in lazily:

```csharp
long cents = table[slot];
if (cents == NotQuoted)
    table[slot] = cents = rates.QuoteCents(line.Zone, bracket, line.Service);
```

| Per cart line | Level 2 | Level 3 |
|---|---|---|
| Find the cached answer | format a string, hash it, compare it | a multiply-add and one array read |
| Allocations | one string | none |

The engine is still called exactly 652 times; what's left of the time is mostly those calls, plus a very short loop over 50,000 lines.

### Guard the packing

A packed key is only correct if every part stays in its range. Zone 13 would quietly land in the next zone's slots and return someone else's price. So the loop checks the zone and the service before indexing (the bracket is clamped by `BracketFor`), and the ranges come from the engine's own constants rather than being copied as numbers. If the carrier adds a zone, `RateEngine.Zones` changes and the table grows with it.

### When memoization is wrong

- **The function isn't pure.** If the call reads the clock, a random number, the current user, or something that changes while you cache it, or if callers rely on its side effects (sending an email, writing a log), remembering the result changes behaviour.
- **The keys are unbounded.** Here there are at most 672. Memoize on a customer ID, a free-text address or an exact weight in grams, and the cache grows with the data and becomes a memory leak. Long-lived caches need a size limit and an eviction policy.
- **The data behind it changes.** A cache is a copy. When the rate card changes, every cached price is wrong. The safest fix is the one used here: the cache lives exactly as long as the data version it was computed from. Long-lived caches need explicit invalidation.
- **Hits are rare.** If nearly every call is a new question, a cache only adds a lookup and memory.
