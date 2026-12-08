## The ticket

> **GAME-417:** Stage 6 turns into a slideshow as soon as the big wave arrives. Playtesters say the game "freezes and then teleports". The profiler puts almost the whole frame in `FindHits`.

The game is a top-down shooter: eight turrets along the bottom of the screen keep firing upwards, and waves of enemies drift around above them. Everything that can collide is a **circle**: bullets have a radius of 3 to 6 pixels, enemies 12 to 30. Every frame the game moves everything, then asks one question: **which bullets are touching which enemies?** Each hit removes the bullet and takes one point of health off the enemy.

The game runs at 60 frames per second, which gives each frame **16.7 ms** for everything: input, AI, physics, sound and drawing. Collision detection should take a small slice of that.

The first version came straight from the rule: a bullet hits an enemy when the distance between their centers is less than the sum of their radii. So for every bullet, filter the enemies by that distance. With 20 bullets and 10 enemies in the first prototype it cost nothing.

Stage 6 has **500 enemies** on screen and a screen full of bullets. Every frame the code measures the distance between every bullet and every enemy, with a square root each time, and allocates a fresh list per bullet to hold the (almost always empty) result. Almost all of those pairs are on opposite sides of the screen.

The harness here simulates **60 frames**, one second of game time. Every level must report exactly the same hits, kills and checksum.

### What you'll learn

- **Broad phase vs narrow phase**: cheaply ruling out pairs that can't touch, before testing the few that might
- Why a square root and an allocation in the innermost loop hurt, and how to compare squared distances instead
- **Sort and sweep** (sweep and prune), and how frame coherence makes sorting nearly free
- A **uniform grid** rebuilt every frame with a counting sort, and how to choose the cell size
- When to reach for quadtrees or bounding volume hierarchies, and what physics engines like Box2D and PhysX do
