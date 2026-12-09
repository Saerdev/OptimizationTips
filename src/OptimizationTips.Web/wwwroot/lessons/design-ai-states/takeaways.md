## Takeaways

- **Separate sensing from deciding.** "Who's nearest? How many are around me?" is expensive and only changes when the world picture does. "Should I run?" is a few comparisons. Run the first on its timer and cache the answer; run the second every frame.
- **A reactive tree re-asks everything.** Ticking a behaviour tree from the root every frame is what makes it responsive, and also what makes every condition re-run its query for every unit. With LINQ over the whole army inside the conditions, that's O(n²) per frame.
- **Make the state explicit.** An enum per unit plus a transition table over cached facts gives the same decisions for a fraction of the work, and the state is something you can log, display and test.
- **Group units by what they're doing.** Packed per-state groups turn "switch on every unit's state" into a few uniform loops. Swap-remove keeps changing state O(1).
- **Watch the worst frame, not just the average.** Sensing every 10 frames cut the average 10×, but put all the work on one frame in ten. Make that work cheap, or spread it (which is a design decision, because it changes when units react).
- **Order independence is what lets you reorganise.** Decisions from a shared picture and damage applied at the end of the frame mean you can process units in any grouping and get the same game.

### What this design costs you

The behaviour tree is the more flexible design. Designers can rearrange priorities, add a branch, or reuse `FindNearestEnemy` in a new tree without touching code, and every node is easy to test on its own. Middleware and editors (and most engines' built-in AI tools) are built around trees for that reason. The state machine moves the priorities into code, and level 3 spreads one soldier's behaviour across three passes and parallel arrays that must be kept consistent by hand. Adding a "Heal" behaviour is a new node in level 1, but a new enum value, transition, group and loop in level 3.

Keep the tree when there are tens of agents with rich, varied behaviour (bosses, companions, a squad of NPCs). Even then, keep the expensive queries out of the conditions: have a sensing step write the blackboard on a timer and let the conditions read it. That alone is most of level 2's gain.

### When *not* to bother

If an AI tick takes a fraction of a millisecond with your real unit counts, on your slowest target device, leave it. A game with 20 enemies doesn't need state groups. And check the queries first: a spatial grid for "who's near me?" (see the bullet-collisions lesson) may fix an O(n²) sensing step without touching the AI design at all.
