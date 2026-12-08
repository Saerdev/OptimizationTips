### Squared distances, no temporary arrays

Same pairs, same answers. What changes is the cost of each check:

- **No square root.** Both sides of `distance < reach` are positive, so it's the same test as `distance² < reach²`, and `dx * dx + dy * dy` is the distance squared. Positions here are whole numbers, so both versions agree exactly. With arbitrary floats the two can disagree for a pair touching to within a rounding error, which no player will ever notice; just use the same test everywhere.
- **Cheapest test first.** If the gap on x alone is already at least the reach, the circles can't touch: one subtraction and two comparisons reject most enemies before we even look at y.
- **No `filter`, no arrays.** Two plain `for` loops, and a hit goes straight into the output. The bullet's fields are read once into locals.

| | Per frame at 12,000 bullets |
|---|---|
| Level 1 | 6M × (a callback, `Math.hypot`) + 12,000 arrays |
| Level 2 | 6M × (a subtraction and two comparisons, usually nothing else) |

Still **O(f · b · e)**, but a much smaller constant: about 10× faster. If your game has a few dozen bullets, this is the version to write.

### What's still slow

It still *looks at* 6 million pairs per frame, and almost all of them are on opposite sides of the screen. The cheap x test rejects them quickly, but we pay for every single rejection. To go faster we have to stop generating pairs that can't possibly touch.

In physics-engine terms, the test "do these two circles overlap?" is the **narrow phase**. What we're missing is a **broad phase**: a cheap way to find the few pairs worth testing.
