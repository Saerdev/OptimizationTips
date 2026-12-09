### Units grouped by state, one tight loop per state

**The structure change:** there are no `Unit` objects any more. `World` holds one array per field (`X`, `Y`, `Health`, `Cooldown`, `Target`, ...), indexed by unit id, and two more structures that the frame is organised around:

- **`TeamPicture`**: at each perception tick, each team's living units are packed into three arrays (`Ids`, `X`, `Y`), in id order. Sensing reads only these, so it walks memory front to back.
- **`Groups`**: one array of unit ids per state, packed at the front. A unit that changes state is swap-removed from one group and appended to another; a unit that dies leaves its group.

A frame is now three passes:

1. **`Sense`** (perception frames only): for each unit, one loop over the enemy team's picture finds the nearest enemy *and* counts the crowd, and one loop over its own team does the same for allies. Level 2 ran three or four LINQ queries per unit, each over the whole army; this is one visit per soldier, a subtraction, two multiplies and two comparisons, with no delegate call.
2. **`ChooseStates`**: the same transition table as level 2, for every living unit, moving it to its new group if the state changed.
3. **`RunStates`**: five loops, one per state. The Chase loop only moves units toward their targets, the Attack loop only swings. No `switch`, no virtual call, the same few instructions for every unit in the loop.

| At 300 soldiers, per perception tick | Level 2 | Level 3 |
|---|---|---|
| Soldiers visited while sensing | ≈ 250,000 via LINQ | ≈ 90,000 in plain loops |
| Cost per visit | a delegate call (or two) | a few arithmetic instructions |

Most of the time saved here comes from the sensing pass, because sensing was most of what level 2 still spent. That also shrinks the spike on perception frames, which level 2 left alone. The state groups help the per-frame part: each loop is short and uniform, the kind of code the JIT (and, even more, the browser's interpreter) runs best.

### Same decisions, any order

The groups process units in a different order from level 1: all patrollers first, then all chasers, and within a group in whatever order swap-remove left them. The results are still identical because the rules were built for it: decisions read only the perception picture and the unit's own state, each unit writes only its own position, and damage is added up in `PendingDamage` and applied at the end of the frame. An integer sum doesn't care about order. If a unit could read another unit's *live* position or health mid-frame, update order would leak into the result, and you couldn't regroup the work like this.

### What it costs

The behaviour is now spread over three passes and five loops, and the arrays have to be kept in step by hand: forget to remove a dead unit from its group and it keeps attacking. Adding a state means a new group and a new loop. For a few dozen units, level 2 is the better trade.
