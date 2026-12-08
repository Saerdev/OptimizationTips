### The original: every bullet against every enemy, with filter

For each bullet the code filters the enemies down to the ones it's touching, using `Math.hypot` and the rule "closer than the sum of the radii", then records a hit for each one. It's short, it reads exactly like the game design document, and it's correct.

The letters we'll use for the whole lesson: **f** is the number of frames (60), **b** the number of bullets, **e** the number of enemies (500).

### Problem 1: every pair, every frame

At the default size that's 12,000 × 500 = **6 million distance checks per frame**, 360 million over the 60 frames, to find about **230 hits per frame**. More than 99.99% of the work answers "no". And it's **O(f · b · e)**: double the bullets *and* the enemies and each frame costs four times as much.

### Problem 2: the inner loop does far more than it needs to

The inner loop runs 6 million times a frame, so everything in it is multiplied by that:

- **`Math.hypot`**, which is surprisingly slow: to be safe against overflow and underflow with huge or tiny numbers, it scales its arguments and takes more care than `Math.sqrt(dx * dx + dy * dy)`. And even a plain square root costs several times an addition, to answer a question that never needed the actual distance.
- **A callback per enemy**: `filter` calls the arrow function, which calls `distance`, for every enemy. V8 inlines a lot of this, but not all of it.
- **An array per bullet**: `filter` allocates a new array 12,000 times a frame, 720,000 times a second, nearly all of them empty. In a game, allocation per frame means the garbage collector eventually has to pause the game to clean up, which is exactly the "freeze, then teleport" the playtesters saw.

Here that's about 70 ms per frame for collisions alone, four whole frames' worth of budget.

> **Spot it in code review:** a loop over one array with a `filter`, `find`, `some` or `includes` over another array inside it. Also `Math.hypot(...) < r` or `distance(...) < r` where `dx * dx + dy * dy < r * r` would do, and `filter`, `map`, `[...spread]` or `{ ... }` inside code that runs every frame.

Press **Run** to see the timing, then move on to level 2.
