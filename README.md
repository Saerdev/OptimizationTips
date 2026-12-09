# Hot Path

**Live site: https://saerdev.github.io/OptimizationTips/**

A hands-on curriculum for making code fast. Every lesson starts from realistic code that a newer engineer would write and ship, then improves it level by level until the final level is **at least 10× faster** than the original. Learners edit, compile and benchmark every level **in the browser**.

The curriculum starts with what every engineer needs and then branches by field:

- **Foundations I** (*stop doing the same work twice*): measuring, hidden loops, hidden copies, expensive calls, waiting. Ends in a checkpoint.
- **Foundations II** (*the core toolkit*): running answers, sort-and-sweep, indexes, allocation, and the first system-design lessons (objects vs. arrays, virtual calls, structs and boxing, IDs instead of references). Ends in a checkpoint.
- Then three **tracks**, each ending in a capstone: **Software Engineering** (data processing, databases, caching, concurrency, search, service design), **Game Development** (the frame loop, spatial queries, engine design; every result is also shown against the 16.6 ms frame budget) and **Machine Learning** (loop order, number types, sparse data, nearest-neighbour search, ML system design). Lessons that matter in several fields are shared between tracks.

Lesson kinds: **lessons** (one file, level by level), **design lessons** (code split across 2–3 files, a structure diagram per level, and sometimes a *change request* that asks the learner to add the same feature to two designs), and **checkpoints/capstones** (slow starting code that takes several seconds in the browser, a target speedup, and a hidden reference solution).

- **C#** is compiled client-side with Roslyn and runs on the .NET WebAssembly runtime (Blazor WebAssembly). No server executes user code. Every lesson has C#.
- **JavaScript** (optional, on some lessons) runs in a Web Worker, so a runaway loop can be stopped.
- Progress is kept in the browser's localStorage; there are no accounts.

## Running it

Requires the .NET 10 SDK.

```powershell
dotnet run --project src/OptimizationTips.Web --urls http://localhost:5240
```

Then open http://localhost:5240. The first C# run downloads the compiler (about 10 MB, lazy-loaded) and takes a few seconds; later runs compile in well under a second.

To publish a static site (any static host works, e.g. GitHub Pages, Azure Static Web Apps, Netlify):

```powershell
dotnet publish src/OptimizationTips.Web -c Release -o publish
```

and serve `publish/wwwroot`. The app needs SPA fallback routing (unknown paths → `index.html`).

### GitHub Pages

`.github/workflows/deploy-pages.yml` runs the lesson tests, publishes, and deploys on every push to `main`. It also runs from the Actions tab via "Run workflow". It also:

- rewrites `<base href>` to `/<repo>/`, or to `/` for a `<user>.github.io` repo
- copies `index.html` to `404.html` so deep links work
- adds `.nojekyll`

One-time setup: in the repo, open **Settings → Pages** and set **Source** to **GitHub Actions**.


## Verifying the lessons

```powershell
dotnet test
```

The rules live in `src/OptimizationTips.Runtime/LessonChecks.cs` and are shared by the test suite and the checker tool. For every lesson they:

1. check the files, metadata, concept tags and curriculum placement (`index.json`, `curriculum.json` and `concepts.json` must agree with the lesson folders),
2. compile every level (and every change-request answer) with the same Roslyn setup the browser uses, with zero warnings,
3. check that every level produces exactly the same result summary as the original,
4. benchmark all levels at the default size: each level faster than the previous one and the last **≥ 10× faster** than the original. Lessons may not use `System.Numerics` vector math, which is slower than scalar code in the browser. Checkpoints and capstones instead need a starting point of at least 100 ms natively and a reference that reaches the target (the browser selftest then checks that the start takes ≥ 4 s and the reference < 1 s there); change requests must keep the optimized design ≥ 5× faster.

To check one lesson while writing it, without rebuilding the tests:

```powershell
dotnet run --project tools/LessonCheck -c Release -- <lesson-id>
```

JavaScript lessons, and every C# lesson on the WebAssembly runtime, are checked in a browser at `/selftest`, which also checks that checkpoints and capstones take at least 4 s to start and finish under 1 s with the reference.

## Project layout

```
src/OptimizationTips.Runtime/    Roslyn compiler wrapper, lesson models, harness contract, benchmark loop, lesson checks
src/OptimizationTips.Web/        Blazor WebAssembly site
  Pages/                         Home (curriculum), PathPage (stage/track), Lesson, Concepts, Playground, About, SelfTest
  Components/                    Code editor, markdown, diff, benchmark chart, frame-budget meter, structure diagram, lesson rows
  Services/                      Lesson loading, curriculum map, progress (localStorage), C# runner, JS runner
  wwwroot/js/                    Editor, highlighter, JS worker runner, storage
  wwwroot/lessons/               All lesson content, plus index.json, curriculum.json and concepts.json
tests/OptimizationTips.Tests/    Lesson verification tests
tools/LessonCheck/               Command-line lesson checker (same rules as the tests)
docs/AUTHORING.md                How to write a lesson
```

## Writing a lesson

See [docs/AUTHORING.md](docs/AUTHORING.md): file layout, `lesson.json`, the harness contract, speed rules, design lessons, change requests, checkpoints and capstones, and the writing style. In short, each lesson is a folder in `src/OptimizationTips.Web/wwwroot/lessons/<id>/`, listed in `index.json`, placed in a stage or track in `curriculum.json`, and tagged with the concepts from `concepts.json` it introduces and uses.
