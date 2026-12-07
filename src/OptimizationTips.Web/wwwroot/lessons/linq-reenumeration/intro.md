## The ticket

> **SUP-1093:** The "Urgent queue" page for support agents takes several seconds to load. Agents have started keeping it open in a tab and never refreshing it.

The urgent queue shows every open ticket with priority 3 or 4, most recently updated first, numbered 1, 2, 3, … so agents can say "I'll take number 4". You wrote it as a LINQ query, which keeps the filtering and sorting rules short and readable, then a loop that turns each ticket into a numbered row for the page.

It was instant in development with a few dozen tickets. Production has a few thousand open tickets on a bad day, and the page gets slower every time the backlog grows. CPU usage on the web server spikes whenever someone opens it.

The query itself is fine. The trouble is *how many times it runs*. It's defined once, but nothing in the code says it only *executes* once.

### What you'll learn

- What deferred execution means, and why a LINQ query is a recipe rather than a list
- How `Count()` and `ElementAt()` in a loop quietly turn O(n log n) into O(n²)
- Why a `ToList()` in the middle of a query only fixes part of the problem
- Materializing a query once with `ToList()` or `ToArray()`, and keeping sorted results in a predictable order
