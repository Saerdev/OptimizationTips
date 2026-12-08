### Squared distances, no temporary lists

Same pairs, same answers. What changes is the cost of each check:

- **No square root.** Both sides of `distance < reach` are positive, so it's the same test as `distance² < reach²`, and `dx * dx + dy * dy` is the distance squared. Positions here are whole numbers, so both versions agree exactly. With arbitrary floats the two can disagree for a pair touching to within a rounding error, which no player will ever notice; just use the same test everywhere.
- **Cheapest test first.** If the gap on x alone is already at least the reach, the circles can't touch: one subtraction and two comparisons reject most enemies before we even look at y.
- **No LINQ, no lists.** Two plain `for` loops, the hit goes straight into the output list. `ref readonly var enemy = ref enemies[e]` reads the enemy in place instead of copying the struct, and the bullet's fields are read once into locals.

| | Per frame at 170 bullets |
|---|---|
| Level 1 | 85,000 × (interface calls, a delegate call, a struct copy, a square root) + 170 lists |
| Level 2 | 85,000 × (a subtraction and two comparisons, usually nothing else) |

Still **O(f · b · e)**, but a much smaller constant: about 20× faster natively, and more than that in the browser. If your game has a few dozen bullets, this is the version to write.

### What's still slow

It still *looks at* 85,000 pairs per frame, and almost all of them are on opposite sides of the screen. The cheap x test rejects them quickly, but we pay for every single rejection. To go faster we have to stop generating pairs that can't possibly touch.

In physics-engine terms, the test "do these two circles overlap?" is the **narrow phase**. What we're missing is a **broad phase**: a cheap way to find the few pairs worth testing.
