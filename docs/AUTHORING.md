# Writing lessons

Everything a lesson needs lives in `src/OptimizationTips.Web/wwwroot/lessons/<id>/`. The site, the test
suite and `tools/LessonCheck` all read the same files. Read two or three existing lessons before writing
one (`particle-system`, `csv-import`, `nearest-driver` are good references for tone and depth).

## Where a lesson sits

- `lessons/index.json` lists every lesson folder.
- `lessons/curriculum.json` places lessons into **stages** (Foundations I, Foundations II: everyone takes
  them in order) and **tracks** (Software Engineering, Game Development, Machine Learning: taken after
  Foundations II). A lesson appears once in the foundations, and can be shared by any number of tracks.
- `lessons/concepts.json` is the concept index. Each lesson lists the concept ids it `introduces` and the
  ones it `uses`. Lessons that introduce a concept you use become your "what you'll need" prerequisites,
  and lessons in other tracks that share a concept are cross-linked ("you've seen this before").

## Kinds of lesson

| kind | levels | notes |
|---|---|---|
| `lesson` | original + 2–3 optimizations | one solution file per level |
| `design` | original + 2–3 redesigns | code split across 1–3 files (prefer 2), structure diagram per level, trade-offs section, optional change request |
| `checkpoint` | starting code + hidden reference | no step-by-step levels: a target speedup, the learner works alone |
| `capstone` | starting code + hidden reference | like a checkpoint, but a whole small system at the end of a track |

C# is required for every lesson. JavaScript is optional; new lessons are C# only unless there's a reason.

## Files

```
<id>/
  lesson.json
  intro.md                 the ticket: scenario, why it matters, "What you'll learn"
  takeaways.md             bullet takeaways + "When *not* to bother" (design: + "What this design costs you")
  csharp/
    harness.cs             builds the input (not timed), calls the solution (timed), describes the result
    level1.cs  level1.md   one-file lessons: code + explanation per level
    level2.cs  level2.md
    ...
    level1/World.cs        design lessons: one folder per level, one file per entry in "files"
    level1/Systems.cs
    level1.md
    reference.cs  reference.md   checkpoints/capstones: the hidden reference solution and its write-up
    change/                design lessons with a change request (see below)
```

## lesson.json

```jsonc
{
  "id": "design-ecs",
  "title": "Every component updates itself through a virtual call",   // the symptom, not the fix
  "summary": "Two sentences: what's slow, and the direction of the fix.",
  "category": "Game development",          // short topic label shown as a chip
  "kind": "design",                        // lesson | design | checkpoint | capstone
  "introduces": ["entity-component-system"],
  "uses": ["data-oriented-layout", "virtual-dispatch"],
  "frameBudget": { "frames": 120 },        // game lessons only: how many frames ONE Execute call simulates
  "notice": "Markdown warning shown above the lesson (rarely needed).",
  "target": 20,                            // checkpoints/capstones only: the speedup to aim for (>= 10)
  "changeRequest": { ... },                // optional, design lessons only
  "variants": {
    "csharp": {
      "sizes": [2000, 5000, 10000],
      "defaultSize": 5000,                 // what the tests benchmark at
      "sizeLabel": "entities (120 frames)",
      "files": ["World.cs", "Systems.cs"], // design lessons only
      "levels": [
        {
          "title": "GameObjects with a list of components",
          "file": "level1",
          "complexity": "O(f·n·c), virtual call per component",
          "diagram": [                     // design lessons: the types this level is made of
            { "name": "GameObject", "kind": "class", "members": ["List<Component> Components", "Transform Transform"], "note": "one per entity, on the heap" },
            { "name": "Component", "kind": "class", "members": ["virtual void Update(float dt)"] }
          ]
        }
      ]
    }
  }
}
```

`kind` for a diagram box is one of `class`, `struct`, `record`, `interface`, `array`, `enum`, `static`.
Keep a diagram to 2–5 boxes with the 2–5 members that matter; it's a sketch, not a UML dump.

## The harness contract

`harness.cs` is identical for every level and is read-only for the learner:

```csharp
public static class Harness
{
    public static Input Setup(int size);           // build input with a fixed seed: new Random(42). Not timed.
    public static Result Execute(Input input);     // calls the solution. Timed. May return Task/Task<T>.
    public static string Describe(Result result);  // one line; every level must produce the same string
    public const bool MutatesInput = true;         // optional: Setup runs again before every timed call
}
```

- The solution is a `public static class Solution` (one-file lessons) or whatever types the design needs,
  as long as the harness's calls compile against every level. Design lessons: the harness calls an entry
  point every level provides with the same signature, e.g. `Simulation.Run(Input)` returning `Report`.
- `Describe` must be **deterministic** and identical across levels: counts, totals and a checksum, never
  timings or hash-set iteration order. Round floating-point totals or build them so every level adds in
  the same order (float reassociation differs between levels: compare rounded values or integer checksums).
- Code runs under the invariant culture. Don't print in the hot path.
- Compile settings: C# latest, `Release` optimization, nullable **disabled**, unsafe allowed, these global
  usings: `System, System.Collections.Generic, System.Diagnostics, System.Globalization, System.IO,
  System.Linq, System.Runtime.InteropServices, System.Text, System.Text.RegularExpressions,
  System.Threading, System.Threading.Tasks`. Anything else (`System.Numerics`, `System.Text.Json`,
  `System.Buffers`, `System.Runtime.CompilerServices`, `System.Collections.Concurrent`) needs a `using`.
- **Zero warnings**, in every level and the harness. Unused variables, unused fields, unreachable code and
  `async` methods without `await` are warnings.
- The browser runs C# on one thread on the WebAssembly interpreter: no `Thread`, no blocking waits
  (`.Result`, `.Wait()`, `Thread.Sleep`, `lock` contention), no file or network I/O. Simulate I/O with
  `await Task.Delay(...)` or with CPU work that models the cost (e.g. a "database" that scans a table per query).
  Lessons about parallelism call a helper in the harness that falls back to a plain loop when
  `OperatingSystem.IsBrowser()` is true (see `parallel-aggregation`).

### What's slow in the browser

The browser runtime doesn't just scale native timings. Some code runs relatively far slower there, and a
lesson built on it teaches the wrong thing. Measured in the browser (2 million elements each):

| Code | Browser time |
|---|---|
| plain `float` math on separate x/y values | 38 ms |
| a small hand-written struct with an operator | 203 ms |
| `System.Numerics.Vector2` subtraction | 355 ms |
| `Vector2.DistanceSquared` | 2,090 ms |
| scalar dot product | 24 ms |
| `Vector<float>` (SIMD) dot product | 55 ms |

- **No `System.Numerics` vector math** (`Vector2/3/4`, `Vector<T>`, `Vector64/128/256/512`, `Matrix3x2`, `Matrix4x4`, `Quaternion`). They are slower
  than scalar code in the browser even though `Vector.IsHardwareAccelerated` says true. The checker
  rejects them, including in comments. For game math, define a small `Vec2` struct in the harness; for
  numeric kernels, use scalar wins (fewer operations, hoisting, several independent accumulators, register
  blocking, better memory order). A takeaway may mention SIMD as a further native-only step.
- Method calls cost several times plain arithmetic, so the browser rewards inlined loops more than native
  .NET does. Don't rely on this for a lesson's main win, but expect browser speedups to differ from native ones.
- The browser-to-native ratio for ordinary code ranges from about 7× (tight array loops) to about 70×
  (allocation-heavy or call-heavy code), which is why exercises are tuned on `/selftest`, not natively.

## Speed rules (checked by the tests and LessonCheck)

- Every level at the **smallest** size produces exactly the same `Describe` string as level 1.
- At the **default** size, each level is at least 1.05× faster than the previous one, and the last level is
  at least 10× faster than the original. **Aim for margins**: each step ≥ 1.5× and the last ≥ 25×, so noise
  on a busy machine or a slow CI runner never fails the build.
- Native timings: keep the original at roughly **40–500 ms** at the default size for lessons and design
  lessons. The browser is roughly 7–100× slower depending on the code, so that is 1–10 s in the browser; confirm on `/selftest`.
- **Checkpoints and capstones**: tune the default size on `/selftest` so the starting code takes **5–10 s in the browser**
  (at least 4 s; the checker only requires ≥ 100 ms natively), and the reference must be under 1 s there and
  at least `target` × faster (make `target` ≥ 20 so the browser run is well under 1 s). Use realistic sizes:
  real catalogue sizes, real frame counts, real batch sizes.
- Sizes: three values, smallest first; the smallest should run the original in well under a second natively.

Check a lesson while you work (no build needed; the checker is prebuilt):

```powershell
dotnet tools/LessonCheck/bin/Release/net10.0/LessonCheck.dll <lesson-id>
```

It prints each level's result string at the smallest size, then timings at the default size, then `PASS`
or the list of problems. `--no-timings` skips the benchmark. Don't run `dotnet build` or `dotnet test`
while other lessons are being checked: the build locks files they use.

## Writing the text

Audience: engineers in their first jobs. Plain, concrete, friendly, no hype.

- **intro.md** starts with `## The ticket` and a blockquote ticket (`> **PAY-311:** ...`) in the voice of
  a real team, then the situation in two or three short paragraphs: what the code does, why it was fine
  until now, what changed. End with `### What you'll learn` and 3–5 bullets.
- **levelN.md** starts with `### <short title>`. Level 1 explains *why* the original is slow with real
  numbers at the default size (count the operations; a small table is great). Later levels explain one
  change each: what changed, why it's faster, what it costs. End level 1 with
  `> **Spot it in code review:** ...`. Keep each to roughly 250–600 words.
- **takeaways.md** starts with `## Takeaways`, 4–7 bold-led bullets, then `### When *not* to bother`.
- Game lessons: talk in frames. The UI shows each result as time per frame against the 16.6 ms budget,
  next to the raw time.
- Design lessons: the slow version must be *good design by textbook standards*. The lesson is that a
  clean design can put work on the hot path nobody asked for. `takeaways.md` must include
  `### What this design costs you`: flexibility, readability, extensibility you gave up, and when the
  original design is the right call. Each levelN.md describes the structure change, not just the code.

## Design lessons

- Split the code into the fewest files that make the structure clear: **2 is ideal, 3 at most**. Every level
  has the same file names (listed in `files`). The learner switches between them in tabs.
- Typical split: the data model (`Model.cs`, `World.cs`, `Tensor.cs`) and the behaviour that runs over it
  (`Systems.cs`, `Pipeline.cs`, `Training.cs`).
- Give every level a `diagram`.

### Change requests

Only for design lessons where the maintainability difference between the designs is striking. The learner
gets a feature request ("add a Poisoned status that deals damage over time") and implements it in two of
the designs: usually the original and the final level.

```jsonc
"changeRequest": {
  "title": "Add a Poisoned status effect",
  "starts": [
    { "label": "Object-oriented design", "from": "level1", "reference": "level1" },
    { "label": "ECS design",             "from": "level4", "reference": "level4" }
  ]
}
```

Files go in `csharp/change/`:

```
change/harness.cs          the harness for the new feature (new input data, same entry point signature)
change/change.md           the request, what to change in each design, and what to notice about the effort
change/level1/World.cs     worked answer for the first design (folder layout, same file names as levels)
change/level1/Systems.cs
change/level4/...          worked answer for the second design
```

Rules: each start's level code must **compile** against `change/harness.cs` unchanged (its result will be
different until the learner adds the feature, which is the point). Both references compile with no warnings,
produce the same `Describe` string as each other, and the optimized design's reference stays at least 5×
faster than the original design's.

## Checkpoints and capstones

```jsonc
"kind": "checkpoint",
"target": 20,
"variants": { "csharp": { "levels": [
  { "title": "Starting code", "file": "level1", "complexity": "O(n²)" },
  { "title": "Reference solution", "file": "reference", "complexity": "O(n log n)", "hidden": true }
] } }
```

- `intro.md`: the ticket, then `### Your goal` (the target speedup, "same result", and a hint of which
  earlier units apply, without giving the fixes away), then `### What you can use` linking the earlier units.
- `level1.md`: a short tour of the starting code (what each part does), **not** where it's slow.
- `reference.md`: how the reference solves it, each fix and how much it contributed, roughly in order of
  impact. Shown only after the learner reveals it.
- A checkpoint mixes 3–5 problems from its stage. A capstone is a whole small system (several classes,
  several bottlenecks of different kinds, at least one design-level problem) in one solution file.
