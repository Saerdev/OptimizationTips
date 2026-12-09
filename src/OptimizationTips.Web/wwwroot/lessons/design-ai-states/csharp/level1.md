### The original: a behaviour tree, ticked from the root every frame

The design is textbook. `World.cs` has the `Unit` objects, the `Perception` picture and the frame loop. `Behaviour.cs` has a small behaviour tree library (`Node` with a virtual `Tick`, `Selector`, `Sequence`, `Condition`) and the soldier's tree:

```text
Selector
├── Sequence   IsHealthBelow(30) → FindNearestEnemy → Flee
├── Sequence   IsOutnumbered → FindNearestAlly → FallBackToAlly
├── Sequence   FindNearestEnemy → IsTargetAlive → Selector(InRange → Attack, Chase)
└── Patrol
```

Each node does one thing and knows nothing about the others. Conditions ask the `Perception` a question; actions move the unit. One tree object is shared by all units, and their memory (`Target`, `Ally`) lives on the unit. Nothing here would fail a code review.

The letters for this lesson: **n** is the number of soldiers (300), **f** the number of frames (180).

### Where the frame goes

Take a healthy soldier who isn't outnumbered, the most common case. Its tick walks the tree from the root: `IsHealthBelow` fails, so the selector moves on to `IsOutnumbered`, which runs **two** LINQ `Count` queries over every soldier in the picture. That fails too, so the third branch runs `FindNearestEnemy`: a `Where` over everyone, then a `MinBy` over the enemies in sight. That's about 3 × n delegate calls, plus 8 to 12 virtual `Tick` calls, for one unit's decision.

| At 300 soldiers | per frame | 180 frames |
|---|---|---|
| Virtual `Tick` calls | ≈ 3,000 | ≈ 0.5 million |
| Soldiers visited by LINQ queries | ≈ 250,000 | ≈ 45 million |
| Of which could have changed since last frame | 1 frame in 10 | |

Every soldier asks about every other soldier, every frame: **O(f·n²)**. Double the armies and each frame costs four times as much.

### The waste is in *when*, not *what*

The questions are the right ones. The problem is how often they're asked. Every answer depends only on the perception picture, and the picture changes on frames 0, 10, 20 and so on. On the 9 frames in between, all 250,000 visits per frame recompute exactly the answers of the frame before.

A behaviour tree has nowhere to keep those answers. It's re-evaluated from the root precisely so it can react to anything, and each condition node is a self-contained query. That reactivity is the feature designers like, and it's also the cost: the tree doesn't know that nothing it asks about can have changed.

### Against the frame budget

Natively this is about 1.4 ms a frame for the AI alone, already a big slice for one system. In the browser, where .NET runs on a WebAssembly interpreter and delegates and virtual calls get no help from a JIT, it's tens of milliseconds a frame: the whole 16.6 ms budget and more, before anything has been drawn.

> **Spot it in code review:** LINQ queries over "all units" inside a condition, a `Tick` or an `Update` that runs per unit per frame; a tree or update loop that re-derives facts which only change on a timer or an event.

Press **Run** to see the timing, then move on to level 2.
