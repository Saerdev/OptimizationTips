### The original: every bullet against every enemy, with LINQ

For each bullet the code asks LINQ for the enemies it's touching, using `Vec2.Distance` and the rule "closer than the sum of the radii", then records a hit for each one. It's short, it reads exactly like the game design document, and it's correct.

The letters we'll use for the whole lesson: **f** is the number of frames (60), **b** the number of bullets, **e** the number of enemies (500).

### Problem 1: every pair, every frame

At the default size that's 170 × 500 = **85,000 distance checks per frame**, 5.1 million over the 60 frames, to find about **12 hits per frame**. More than 99.9% of the work answers "no". And it's **O(f · b · e)**: double the bullets *and* the enemies and each frame costs four times as much.

### Problem 2: the inner loop does far more than it needs to

The inner loop runs 85,000 times a frame, so everything in it is multiplied by that:

- **A square root.** `Vec2.Distance` calls `MathF.Sqrt`, which costs several times an addition or multiplication, to answer a question that never needed the actual distance.
- **A delegate call per enemy**, through `IEnumerable<Enemy>`: the enumerator's `MoveNext` and `Current` are interface calls, and each `Enemy` struct (28 bytes) is copied into the lambda's parameter.
- **A `List` per bullet**: `ToList()` allocates a new list 170 times a frame, 10,200 times a second, nearly all of them empty. In a game, allocation per frame means the garbage collector eventually has to stop the game to clean up, which is exactly the "freeze, then teleport" the playtesters saw.

Natively that's only about 1 ms per frame. But in the browser, where .NET runs on WebAssembly and LINQ, delegates and small structs passed by value lose most of the optimizations the native JIT gives them, it's around **100 ms per frame**: six frames' worth of budget, for collisions alone.

> **Spot it in code review:** a loop over one collection with a `Where`, `Any`, `FirstOrDefault` or `Count` over another collection inside it. Also `Distance(...) < r` where `DistanceSquared(...) < r * r` would do, and `ToList()` or `new` inside code that runs every frame.

Press **Run** to see the timing, then move on to level 2.
