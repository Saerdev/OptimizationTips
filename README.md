# Hot Path

**Live site: https://saerdev.github.io/OptimizationTips/**

A website that teaches common code optimizations to engineers in their first job. Each lesson starts from realistic code that a newer engineer would write and ship, then improves it over 2–3 levels until the final level is **at least 10× faster** than the original. Learners edit, compile and benchmark every level **in the browser**.

- **C#** is compiled client-side with Roslyn and runs on the .NET WebAssembly runtime (Blazor WebAssembly). No server executes user code.
- **JavaScript** runs in a Web Worker, so a runaway loop can be stopped.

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

For every lesson and every C# level, the tests in `tests/OptimizationTips.Tests`:

1. compile it with the same Roslyn setup the browser uses, with zero warnings,
2. check that every level produces exactly the same result summary as the original,
3. benchmark all levels at the lesson's default size and require each level to be faster than the previous one, and the last one to be **≥ 10× faster** than the original.

JavaScript lessons (and the C# lessons on the WebAssembly runtime) are checked in a browser at `/selftest`, which runs the same checks there.

## Project layout

```
src/OptimizationTips.Runtime/    Roslyn compiler wrapper, lesson harness contract, benchmark loop (shared by site and tests)
src/OptimizationTips.Web/        Blazor WebAssembly site
  Pages/                         Home, Lesson, Playground, About, SelfTest
  Components/                    Code editor, markdown, diff view, benchmark chart, output panel
  Services/                      Lesson loading, C# runner, JS runner
  wwwroot/js/                    Editor, highlighter, JS worker runner
  wwwroot/lessons/               All lesson content (see below)
tests/OptimizationTips.Tests/    Lesson verification tests
```

## Writing a lesson

Each lesson is a folder in `src/OptimizationTips.Web/wwwroot/lessons/<id>/`, listed in `lessons/index.json` (the order on the home page):

```
lesson.json            title, summary, category, difficulty, and per language: sizes, default size, levels
intro.md               "## The ticket": the realistic scenario
takeaways.md           key points and "when not to bother"
csharp/harness.cs      data model + static class Harness { Setup(int size); Execute(input); Describe(result); }
csharp/level1.cs       public static class Solution { ... }   (same signature in every level)
csharp/level1.md       explanation of this level
javascript/...         the same, with harness.js defining setup(size), execute(input), describe(result)
```

- `Setup` builds deterministic input (fixed random seed) and is never timed. `Execute` calls the solution and is timed; it may be `async`.
- `Describe` returns a summary (counts, totals, a position-weighted checksum) used to prove every level computes the same answer.
- If the solution mutates its input, declare `public const bool MutatesInput = true;` (C#) or `const mutatesInput = true;` (JS), and a fresh input is built before every timed call.
- Pick sizes so level 1 runs in roughly 10–80 ms natively at the default size: the WebAssembly interpreter is 10–30× slower and the page is blocked while C# runs.

Run `dotnet test` after adding a lesson, then `/selftest` in a browser for the JavaScript variant.

## Lessons

The home page groups lessons by `difficulty` (Beginner, Intermediate, then Advanced), keeping `index.json` order within each group.

**Beginner**

| Lesson | Languages | Levels |
|---|---|---|
| Searching a list inside a loop | C#, JS | `Where`/`filter` per item → group once → single pass with running totals → dense-ID array |
| Building a big string with += | C# | `+=` in a loop → `StringBuilder` with a temp string per row → chained `Append`, pre-sized |
| Removing items from a list in a loop | C#, JS | `Remove` while looping over a copy → backwards `RemoveAt` → `RemoveAll` / in-place compaction |
| Counting words with a list | C#, JS | `List.Contains` + `Count` → `Dictionary` → one pass over the characters, top-10 selection |
| Re-running a LINQ query by accident | C# | `Count()`/`ElementAt(i)` on a deferred query → `ToList()` in the wrong place → run the query once |
| Using exceptions to detect bad input | C# | parse, wrap, rethrow, log → `TryParse` → span parsing, no `Split` |
| Awaiting HTTP calls one at a time | C#, JS | sequential `await` → `Task.WhenAll` / `Promise.all` → de-duplicate first |

**Intermediate**

| Lesson | Languages | Levels |
|---|---|---|
| Re-sorting everything to find the top 10 | C#, JS | re-sort on every score → sorted insert → min-heap of size 10 |
| Parsing log lines with a new Regex every time | C# | `new Regex` per line → one static `Regex` → span parsing, ordinal timestamp compare |
| Recomputing a rolling average from scratch | C#, JS | `Where`/`filter` over all samples per point → walk back to the window edge → running sum with two pointers |
| Checking every pair for overlapping bookings | C#, JS | `Any`/`some` over all bookings → group by room first → sort each room and sweep |
| Gluing IDs into string keys | C#, JS | `$"{store}-{product}"` keys → tuple key, one lookup → packed `int` key → flat array |
| Re-adding up the org chart for every manager | C#, JS | `Where` + recursion per employee → reports lookup → memoized totals → one bottom-up pass over arrays |
| Splitting a payments CSV into millions of strings | C#, JS | `Split` + `decimal.Parse` + `GroupBy` → spans, no allocations → amounts straight into cents → one forward pass over the characters |
| Frame drops when the particles fly (game dev) | C#, JS | a class per particle, `Remove()` the dead from a copy → one-pass `RemoveAll` / compaction → preallocated pool of arrays with swap-remove |
| Recomputing the fog of war for every tile, every tick (game dev) | C#, JS | every tile asks every unit → each unit marks its own square → precomputed circles, redraw only units that moved → one clipped run per circle row |

**Advanced**

| Lesson | Languages | Levels |
|---|---|---|
| Every dashboard tile re-scans a list of fat objects | C#, JS | LINQ query per tile → plain loop → copy into columns (struct of arrays, integer cents) once → daily totals with prefix sums, a few lookups per tile |
| Intersecting user segments one hash set at a time | C#, JS | `Intersect` per campaign → a `HashSet` per segment, built once → dense-ID `bool[]` → bitsets, AND 64 users at a time |
| "Did you mean…?" against the whole catalog | C#, JS | full Levenshtein matrix per pair → two reused rows → banded DP with early exit → group by length, letter-mask pre-filter |
| Sorting every driver to find the nearest one | C#, JS | sort all drivers by haversine distance → one pass keeping the minimum → latitude-sorted strip with a safe cut-off → 500 m grid searched ring by ring |
| Testing every bullet against every enemy (game dev) | C#, JS | every pair with LINQ / `filter` and a square root → squared distances, no temporaries → sort and sweep along x → uniform grid rebuilt every frame |
| Every unit in the selection searches the map with lists (game dev) | C#, JS | Dijkstra with lists for the open and closed sets → priority queue + hash set → A* → A* over flat arrays → one flow field per destination |