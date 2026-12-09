### Each system owns reusable buffers

The first redesign is the one most teams reach for: **every system keeps its own scratch space** as fields, allocated once and cleared before each use.

- `World.Nearby` becomes `World.QueryInto(center, radius, results)`: the **caller** owns the result list, and the world just fills it. No iterator, no list per call.
- `AiSystem` keeps a `List<Agent> visible` and a fixed `Agent[3]` for the three closest enemies, kept in order by a small insertion step as enemies are found (with the same tie-breaking as `OrderBy`, so the results match exactly). Health sums are two integer counters. `Support`, the backup around each target candidate, runs its own query into a second list, `backup`, because `visible` still holds the sightings of the agent being decided.
- `SteeringSystem` keeps one `List<Agent> nearby` for its queries and one `List<Vec2> forces`, cleared per agent. Flock centre and heading are running sums.
- `PhysicsSystem` keeps a `List<Agent> touching`.
- `RenderSystem` keeps four per-layer lists and the final draw list. Batching by layer is just appending to the right list, and the draw list is the four lists one after the other.

The lists grow to the size of the busiest agent during the first frames and then never allocate again.

| At 1,000 agents, 60 frames | Level 1 | Level 2 |
|---|---|---|
| Allocated per frame | ≈ 2.6 MB | 0 (after warm-up) |
| Garbage collections | some, more on small devices | none |
| Time natively | ≈ 1.5 ms per frame | ≈ 0.4 ms per frame |

About **3.5× faster**, and the hitches are gone: with nothing to collect, the GC never runs.

### What it can't fix

Each buffer belongs to one system and is **overwritten for the next agent**. So nothing a system works out can be handed to the next one. The AI has the list of everyone in sight; steering needs a subset of exactly that list (who's within 20 px, which allies are within 48 px), and physics needs another (which enemies are within 10 px). But by then the AI's list holds the last agent's sightings, so each system queries the grid again: **four queries per agent per frame**, each walking 9 grid cells, to find answers that are all subsets of the first one. The AI is worse still: to weigh up a target candidate it queries around that candidate and adds up its allies, a number the candidate's own AI turn already worked out (and threw away).

The obvious fix, "give every agent its own lists", brings the allocations back (or a thousand lists of a thousand sizes to manage). What the systems need is temporary memory that lives exactly as long as the **frame**, not as long as one agent's turn in one system. Level 3 gives them that.
