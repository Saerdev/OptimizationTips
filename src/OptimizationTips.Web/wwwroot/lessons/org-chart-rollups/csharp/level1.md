### The original: scan for reports, recurse, repeat for everyone

The code follows the definition exactly: *a manager's team is their direct reports, plus each report's team.* `SumTeam` finds the direct reports with `Where`, recurses into each one, and adds it all up. Then `GetRollups` calls it for every employee. It's short, obviously correct, and it has two separate problems stacked on top of each other.

### Problem 1: every call scans the whole company

The list only knows each person's *manager*. To find someone's *reports*, `Where(e => e.ManagerId == managerId)` checks all 1,500 employees, even for the 1,268 people who have no reports at all. Each of those calls also allocates a closure and an iterator.

### Problem 2: every team is added up again for each of its managers

`SumTeam(cfo)` walks the whole finance department. Then `GetRollups` moves on to the head of accounting and walks accounting *again*, then each team lead in accounting walks their team *again*. A person six levels down gets visited seven times: once for themselves and once for each manager above them.

### Adding it up

At the default size (1,500 employees, about 6.5 managers above the average person) that's **11,177 calls** to `SumTeam`, and each one scans the full list:

11,177 calls × 1,500 employees ≈ **16.8 million** `ManagerId` comparisons

to produce 1,500 pairs of numbers. Double the company and both factors grow (more calls, *and* longer scans), so the runtime goes up more than 4×. This is **O(n² × depth)**.

> **Spot it in code review:** a `Where`, `First`, `Any` or `Count` over the *whole* collection inside a recursive function, especially one that's also called in a loop over the same collection.

Press **Run** to see the timing, then move on to level 2.
