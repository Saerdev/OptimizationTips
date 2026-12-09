### The original: a new state for every event

`Model.cs` has two records. `Claim` holds a claim's status, its `LineItem[]`, `Payment[]` and `AuditEntry[]`, and the approved and paid totals. `WorkflowState` holds every claim in a dictionary. Neither has a setter.

`Workflow.cs` is a fold. `Run` calls `events.Aggregate(WorkflowState.Empty, Apply)`. `Apply(state, event)` finds the claim, calls the pure `Apply(claim, event)` to get its next version, and builds the next state: a copy of the dictionary with that one entry replaced. `Apply(claim, event)` writes an audit entry (accepted or rejected, using the shared `ClaimRules`), then applies the change: `Items.Append(item).ToArray()`, `Items.Where(...).ToArray()` for a removal, `Items.Select(...)` for a dispute.

It's correct by construction: no method modifies anything it was given.

### What one replay does

At the default size, **600 claims** and about **34,000 events**, interleaved like real traffic. For each event:

| Copy | Size | Per replay |
|---|---|---|
| the claims dictionary | every claim in flight, ~600 entries | ~34,000 × 600 ≈ **20 million** entries copied, plus 34,000 hash tables allocated and thrown away |
| `History.Append(...).ToArray()` | the claim's audit trail so far, ~28 on average | ~1 million entries |
| `Items` rebuilt on add, remove, dispute | the claim's line items so far | about half a million items |
| `claim with { ... }` | the record itself, twice per event | ~68,000 records |

Every one of those copies is a new allocation, and almost all of them become garbage on the next event. The garbage collector has to find and reclaim them, and the copy loops have to touch memory that was just written for the previous version.

Copying the whole state to change one claim makes the replay **O(e · c)**: double the claims in flight and each event copies twice as much, while there are also twice as many events. That's why the replay got slow so suddenly. The per-claim arrays add **O(h²)** per claim, for h events on the claim: each append copies everything before it.

Run it: about **110 ms** natively, which is seconds in the browser, for a replay that does about 34,000 small updates.

### Why it's still a good design

Immutability buys real things: snapshots that are safe to share, no "who changed this?" bugs, pure functions that are trivial to test, and deterministic replays. The design isn't wrong. It just pays for those guarantees on every event, including for the 99.99% of intermediate states nobody ever looks at.

> **Spot it in code review:** `x with { List = list.Append(item).ToArray() }`, `new Dictionary<,>(state) { [key] = value }`, or `[.. old, item]` inside a loop or a per-event handler. Each looks like "add one thing"; each copies everything there already is.
