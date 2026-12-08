### Update in place, compact with a write pointer

Two changes, both about not creating things you don't need.

**Mutate the vectors instead of replacing them.** `velocity.y += GRAVITY * DT` changes the particle's existing vector; `p.velocity = scale(add(...))` built new ones every frame. Same arithmetic, same order, same results, and no garbage per particle per frame.

**Remove the dead in the same pass, with a write pointer.** `read` visits every particle; `write` is where the next survivor belongs. Survivors are copied at most once, straight to their new slot, and `particles.length = write` chops off the rest in one step:

```js
if (p.life > 0) particles[write++] = p;
// ...after the loop:
particles.length = write;
```

No copy of the array, no `indexOf`, no shifting the tail once per dead particle. The clean-up is **O(n)** per frame, the same as the update, so the run is **O(f·n)**.

| | Work at 10,000 particles |
|---|---|
| Level 1 | ≈ 1.35 billion elements searched or shifted, millions of temporary objects |
| Level 2 | ≈ 4.6 million particle updates, one array for the whole run |

### What's still left

- **Every spark is still three new objects** (the particle and its two vectors): about 270,000 objects over the run. Fewer than before, but still GC work that arrives exactly when an explosion goes off.
- **The data is scattered.** The array holds references to objects spread over the heap; each one has its own header, and the update loop chases a pointer per particle and two more for its vectors.

`filter((p) => p.life > 0)` would also be O(n) per frame and is fine for most code, but it builds a new array every frame. In a game loop, reusing the one you have is the habit worth building.
