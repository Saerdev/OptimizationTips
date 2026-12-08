## The ticket

> **GAME-412:** The game stutters whenever something big explodes. The profiler shows the frame time jumping from 6 ms to over 40 ms for a second or so, with garbage collections right in the middle of it.

The particle system is the usual one. Emitters create particles (sparks, smoke, embers, debris); every frame each particle gets pulled down by gravity, slowed by drag, moved by its velocity, bounced off the floor and aged by one frame; when its life runs out, it's removed. With a few hundred particles on screen, nobody ever looked at it.

Then the effects artist turns up the explosions. Each one now throws thousands of particles into the air at once, and that's exactly when the game hitches. At 60 frames per second you have **16.7 ms per frame** for *everything*: input, game logic, physics, audio and drawing. The particles were never meant to take more than a millisecond or two of that.

The code is short and every step is "obviously O(1)": create a particle, update it, remove it. The trouble is what those steps cost when you do them thousands of times per frame: an **allocation** per particle, a **copy** of the list every frame, and a **remove** that searches and shifts the whole list, once per dead particle.

### What you'll learn

- Why `Remove` / `splice` in a loop turns a linear clean-up into a quadratic one
- How per-frame allocations turn into GC pauses, and why games avoid them in the hot loop
- Object pools: allocate once, reuse the slots
- Swap-remove: O(1) removal when the order doesn't matter
- Struct-of-arrays layout, and why packed numbers in a row are cache-friendly
