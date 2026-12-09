### A private mutable builder, frozen at the boundary

Ask who can actually observe the intermediate states. In a replay, nobody: `Run` takes events and returns the final claims. So make the inside of `Run` mutable, and keep the outside immutable.

- `ClaimBuilder` is a plain mutable class: `List<LineItem>`, `List<Payment>`, `List<AuditEntry>`, settable status and totals. It's the working copy, and it never leaves `Workflow`.
- `Run` keeps a `Dictionary<int, ClaimBuilder>` and applies each event **in place**: `claim.Items.Add(...)`, `claim.Items[index] = ... with { Disputed = true }`, `claim.Status = ...`.
- At the end, each builder is **frozen** once: `Freeze()` copies its lists into new arrays and returns a `Claim` record. The arrays belong to that `Claim` only, so later changes to the builder couldn't leak into it.

The public model is level 1's again: `Claim` with plain arrays. Callers can't tell the difference, and they keep every guarantee they had: what they receive never changes.

This is the same split .NET uses itself: `StringBuilder` → `string`, `ImmutableArray.CreateBuilder()` → `ToImmutable()`, `ImmutableDictionary.ToBuilder()`.

### What changed per event

| | Level 2 | Level 3 |
|---|---|---|
| find the claim | tree lookup | one hash lookup |
| append to history | ~log₂ h new tree nodes | `List.Add`: one store (occasionally a resize) |
| new records per event | the `Claim` twice, `WorkflowState`, ~20 nodes | the `AuditEntry` and the item or payment |
| copies of a claim's data | per event | **once**, in `Freeze()` |

About **2.9 ms**: **16× faster than level 2** and **~38× faster than the original**, with the same claims, items, payments and audit trail.

### What you gave up

- **Intermediate snapshots.** Level 1 and 2 could hand out the state after any event for free. Here, a snapshot means freezing (copying) the claims you need. If a UI wants a live view while replaying, freeze on demand, or emit change events.
- **Purity.** `Apply` now mutates its argument. It's still easy to test (create a builder, apply, `Freeze()`, compare), but the compiler no longer stops someone from keeping a reference to a builder and changing it later. Keeping `ClaimBuilder` out of every public signature is what keeps the guarantee.
- **Thread safety inside `Run`.** The builders aren't safe to share. They don't need to be: one call owns them.
