## The ticket

> **GAME-731:** Siege mode drops below 30 fps as soon as the two armies meet. With 300 soldiers on the field the profiler shows `Selector.Tick` and LINQ's `Count` and `MinBy` at the top, and the frame time keeps climbing with every unit the designers add.

Every soldier runs the same **behaviour tree**, built from small reusable node classes: `Selector` tries its children in priority order, `Sequence` runs them in order, conditions like `IsOutnumbered` and `FindNearestEnemy` ask the world a question, and actions like `Chase` and `Attack` move the unit or swing its sword. The designers love it: the soldier's whole brain is one readable expression in `SoldierBrain.Build()`, and adding a behaviour is adding a branch.

The rules are simple. Badly hurt and an enemy in sight: run. Outnumbered: fall back to the nearest ally. Otherwise fight the nearest enemy, and if there's nobody around, patrol. Units don't see the live battlefield: a **perception tick** takes a picture of it 6 times a second (every 10 frames), and every decision is made against that picture. That's the soldiers' reaction time, and it's what the designers tuned the game around. It also means every unit sees the same battlefield, whatever order the units update in.

The tree is ticked from the root, for every unit, every frame, the way behaviour trees are meant to run. And every tick, the conditions ask their questions again: count the enemies around me, count the allies, find the nearest enemy. Each question is a LINQ query over every soldier in the picture. But the picture only changes every 10 frames, so 9 out of 10 of those answers are the same as last frame's.

The harness plays **180 frames** (3 seconds) of a battle. Every level must make exactly the same decisions: the same hits, survivors, activity counts and positions.

### What you'll learn

- How a behaviour tree ticked from the root turns "is anything nearby?" into an O(n²) query every frame
- Separating **sensing** (expensive, on a timer) from **deciding** (cheap, every frame)
- Explicit **state machines**: an enum per unit and transitions that read cached facts
- Grouping units by state so each state runs as one tight, uniform loop over packed arrays
- Why the average frame and the worst frame are different problems
