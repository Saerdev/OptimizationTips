### Each system processes its queue as a batch

`Game.cs` is the same as level 2 (the damage event even loses its `HealthAfter`, since nothing needs it now). The change is inside the systems: each one treats its queue as a **batch**. First it gathers what changed this frame, which is cheap, then it does the expensive part once per thing that changed.

**Health bars: once per bar, not once per hit.** The damage loop only marks the target dirty (`bool[] dirty` plus a `List<int>` of dirty units, so each unit is added once). Afterwards, each dirty bar is rebuilt once, from the unit's current health, which is exactly what the last hit would have left on screen. This is a dirty flag, applied to a frame's worth of events.

**Combat log: store data, format on display.** The scrollback keeps the last 100 hits as `DamageEvent` structs in a ring buffer. Text is only produced for what the log window shows: the newest 8 lines, once per frame. If a frame has more than 100 hits, the older ones would be pushed out of the scrollback before anyone could see them, so they're never even copied in. (Scrolling back would format lines from the ring buffer on demand.)

**Sound: count, then cap.** Count the hit, crit, death and fanfare requests in the frame, then play `Min(requests, 4)` of each. Same result as asking the mixer once per event.

**Achievements and stats: aggregate first.** One pass finds the player's biggest hit and kills this frame; then each achievement is checked once. Stats add `queue.Count` to the totals.

| At 1,000 units (f = 120) | Level 2 | Level 3 |
|---|---|---|
| Health labels built | 33,638 | 4,540 |
| Log lines formatted | 33,287 | 960 (8 per frame) |
| Sound mixer requests | ≈ 34,000 | 480 (4 per frame) |

The 33,287 hits and 351 respawns touch only 4,540 distinct (unit, frame) pairs, because both armies focus their fire, which is how real battles look too. Big-O hasn't changed, **O(f · (h + n))**, but the per-hit work is down to a few array writes, and the expensive work is proportional to *what changed on screen*, not to how many things happened.

### Why this is only possible with queues

An immediate handler can't batch: when `OnDamaged` runs, it doesn't know whether another hit on the same unit is coming in 2 microseconds. It has to update the label now or risk showing a stale one. A queue processed at a fixed point in the frame is a promise that *this is everything*, and that promise is what lets a system collapse 20 updates into one.

### What it costs

- **Latency of one system step.** Nothing reacts mid-frame. For UI, sound and stats that's invisible (the screen is drawn once per frame anyway), but gameplay reactions that must happen *before the next shot* (a shield that pops at 10% health and blocks the rest of the volley) can't be listeners; they belong in the combat code, or in a system that runs before it.
- **The equivalence argument has to be made, rule by rule.** Level 3 gives identical results here because the rules are monotonic counters, per-frame caps and "what's on screen at the end of the frame". A rule like "a combo breaks if any other unit hits the target in between" needs each event in order; a system like that loops over its queue one event at a time (as in level 2), and that is fine.
