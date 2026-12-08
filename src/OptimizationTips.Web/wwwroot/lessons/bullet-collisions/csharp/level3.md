### Sort and sweep along x

Our first broad phase. A bullet and an enemy can only touch if their centers are less than **36 px** apart on x (the largest bullet radius, 6, plus the largest enemy radius, 30). So:

1. **Sort** both lists by x. `Array.Sort(keys, items)` sorts an array of x positions and carries an array of indices along with it, so we never move the structs themselves.
2. **Sweep** the enemies from left to right. For each enemy, the bullets that might touch it form a **window** of the sorted bullets: x from `ex - 36` to `ex + 36`. As the enemies move right, so does the window. Its left edge (`first`) only ever moves forwards, so skipping bullets that are too far left costs O(b) for the whole frame, not per enemy.
3. Run the narrow-phase test from level 2 on the bullets inside the window.

At the default size a window holds about 5 bullets, so instead of 85,000 pairs a frame we test about **2,500**. Here **n** is b + e, everything we sort, and **s** is the number of pairs inside the windows, so a frame costs **O(n log n + s)**.

The order in which the hits are found has changed, but the harness counts every hit once regardless of order, so the results are identical.

### Frame coherence: sorting almost for free

Between two frames nothing moves far: a bullet moves at most 13 px. So the order from the last frame is *almost* sorted, and **insertion sort** on an almost-sorted list is close to O(n). This is the classic **sweep and prune** (SAP) that many physics engines use: keep the sorted lists between frames, and fix them up with a few swaps.

There's a catch, and this game has it: entities that *teleport*. Every bullet that hits or leaves the screen reappears at a turret, a long way along the sorted list, and insertion sort has to shift everything in between. Whether insertion sort still wins depends on how many objects teleport each frame compared with how many there are, and in a busy wave that changes from frame to frame. `Array.Sort` from scratch has no bad cases, so it's the safer default; measure before you switch.

### What's left

A window is a vertical strip, 72 px wide and the full height of the screen. Every bullet in the strip is tested against the enemy, even the ones 1,000 px away vertically. The more objects share the same x (a column of bullets fired from one turret, say), the worse it gets: sort and sweep only prunes along one axis.
