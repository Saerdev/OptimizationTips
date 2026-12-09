## The ticket

> **CLM-417:** Replaying a day of claim events (we do it after every deploy, and for every audit request) used to take a moment. Now that the body-shop integration sends one event per line item, it takes long enough that the audit team files tickets about it.

The claims service is modelled the way the architecture guide recommends: **immutable records** and **pure functions**. A `Claim` never changes. Each event (a line item added, disputed or removed, a note, an approval, a payment, a reopening) goes through `Apply(claim, event)`, which returns a *new* `Claim` built with `with` expressions and `Append(...).ToArray()`. The whole workflow is a fold: `events.Aggregate(WorkflowState.Empty, Apply)`, and each step produces a new `WorkflowState` holding every claim.

It's a lovely design. Every step is a pure function you can unit-test with two lines. Any state can be handed to a report or another thread without locks, because nothing will ever change under it. Replaying the event log reproduces exactly the same result, every time.

What changed is volume. Claims used to have a dozen events; with the body-shop integration they have about 57, and a day has hundreds of claims in flight at once. Each event copies the claim's arrays, and each event also copies the **dictionary of every claim**, to change one entry. The copying grows with *events × claims*, and none of it is the business logic.

### What you'll learn

- What "immutable" costs: a `with` expression copies the record, and `Append(...).ToArray()` copies the whole array
- Why copying a whole state per event is quadratic, and how to count it
- **Persistent collections** (`ImmutableList`, `ImmutableDictionary`): structural sharing, O(log n) updates, and their constant factor
- The **builder pattern**: mutate a private working copy in the hot path and freeze it into immutable records at the boundary
- How to keep immutability's guarantees where they matter, and drop the cost where nobody can see it
