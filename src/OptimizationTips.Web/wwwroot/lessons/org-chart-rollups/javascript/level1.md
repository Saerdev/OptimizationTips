### The original: filter for reports, recurse, repeat for everyone

The code follows the definition exactly: *a manager's team is their direct reports, plus each report's team.* `sumTeam` finds the direct reports with `filter`, recurses into each one, and adds it all up. Then `getRollups` calls it for every employee. Two separate problems are stacked on top of each other.

### Problem 1: every call scans the whole company

Each row only knows its *manager*. To find someone's *reports*, `filter` calls the arrow function for all 1,500 employees and builds a new array, even for the roughly 1,250 people who have no reports at all.

### Problem 2: every team is added up again for each of its managers

`sumTeam(cfo)` walks the whole finance department. Then the outer `map` moves on to the head of accounting and walks accounting *again*, then each team lead walks their team *again*. A person six levels down gets visited seven times: once for themselves and once for each manager above them.

### Adding it up

At the default size (1,500 employees, about 6 or 7 managers above the average person) that's roughly **11,000 calls** to `sumTeam`, each scanning the full array:

~11,000 calls × 1,500 callback calls ≈ **16 million** callback calls, plus ~11,000 throwaway arrays

to produce 1,500 pairs of numbers. Double the company and both factors grow, so the runtime goes up more than 4×. This is **O(n² × depth)**.

> **Spot it in code review:** `filter`, `find`, `some` or `includes` over the *whole* array inside a recursive function, especially one that's also called from a loop over the same array.

Press **Run** to see the timing, then move on to level 2.
