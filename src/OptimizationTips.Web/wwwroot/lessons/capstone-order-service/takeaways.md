## Takeaways

- **Clean layers can each hide a hot path.** Lazy entities, text-driven rules, exceptions with good messages, a flexible event bus: each is a reasonable design choice, and each put per-line work on the hot path that nobody asked for.
- **Count round trips first.** At 5,000 orders the query count went from 19,987 to 12. Lazy loading is the classic way a tidy domain model turns into N+1; load what a use case needs up front, in a few set-based queries.
- **Parse configuration once.** Rules, tax tables and patterns that are read as text are fine, as long as they're read *once* per run, not once per record. Keep the text format for the people who maintain it, and compile it into data structures for the code that uses it.
- **Expected outcomes are return values.** A discount code that doesn't apply happens thousands of times a day. Return the reason; save exceptions for things that really are exceptional.
- **Memoize where the inputs repeat.** For one day, a code check depends only on `(code, category)`: a few hundred questions asked thousands of times.
- **Dispatch by type, not by reflection.** Register handlers per event type once and call them through the interface.
- **Measure the whole system.** The biggest fix was a design change in the repository, not a line in a loop. Timers around each part showed it immediately.

### When *not* to bother

On a normal day of a few hundred orders the starting code closes the day in well under a second, and every part of it is easy to change. Eager loading and compiled rules are worth having anyway, because they scale with the business. A typed event bus and a one-pass report matter only when the volume does; keep the simpler versions until a profile says otherwise.
