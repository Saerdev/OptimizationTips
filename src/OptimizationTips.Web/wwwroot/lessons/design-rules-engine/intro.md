## The ticket

> **RISK-208:** Since the fraud team added the per-category spending limits, screening a batch takes longer than the batch window. Payments are queueing behind it at peak. The rules themselves are fine; the engine needs to keep up.

Every few seconds the payments service hands fraud screening a batch of card transactions. Screening checks each one against the fraud team's **rules**, in order, and the first rule that matches decides: *decline*, send to manual *review*, or *approve*. If nothing matches, the transaction is approved.

The rules aren't code. The fraud team edits them in an admin screen and they arrive as JSON: `all`, `any` and `not` nodes, and comparisons like `Amount > 800` or `MerchantCategory == "Crypto"`. The engine is a textbook **Composite + Interpreter**: each JSON node becomes a small rule object, `IsSatisfiedBy(record)` walks the tree, and comparisons read the named field from the record by reflection. It knows nothing about transactions, so the same engine screens refunds and sign-ups too. New rules ship without a deploy. It's a design people are proud of, and rightly so.

It was fast with the original nine rules. Then the team added a table of spending limits, one rule per merchant category and customer tier, and the rule set went from 9 to **47**. Every transaction now walks 47 trees, and every comparison does a reflection lookup, boxes two values and, for enum fields, parses a string. The work grows with *rules × transactions*, and none of it is the fraud logic.

### What you'll learn

- What an interpreter costs per node: virtual calls, reflection, boxing and parsing that happen for every record
- **Compile once, run many**: turning the rule tree into typed delegates when the rules load, not when they run
- Evaluating rules a **column at a time** into bitmasks, so the tree is walked once per batch instead of once per record
- Reusing work that many rules share (the same `MerchantCategory == X` test asked by 36 rules)
- What each step costs in flexibility, and what adding a new operator looks like in each design
