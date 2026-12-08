## The ticket

> **HR-187:** On the org chart page, show each person's total team size and total team payroll (everyone below them, not just direct reports).

The employee list comes from the HR system as a flat table: each row has an `Id` and a `ManagerId`, and the CEO's `ManagerId` is empty. That's the standard way to store a tree in a database: every node points at its **parent**, and the tree is only implied.

The first version reads like the definition. A manager's team is their direct reports plus each report's team, so: find the direct reports, recurse into each one, add it all up. Do that for every employee. With the 12-person test company it's instant, and the numbers are right.

Then it ships to a customer with 1,500 people and the page hangs before it draws. There's only one loop and one small recursive function. The trouble is what they repeat: every call **scans the whole company** to find someone's reports, and every team gets **added up again for each of its managers** all the way to the CEO.

### What you'll learn

- How recursion over parent pointers hides a scan inside every call
- Building a children index once, so "who reports to X?" is a lookup
- Memoization: when every ancestor asks the same question, answer it once
- Rolling totals up a tree in one bottom-up pass, with arrays and no recursion (and no stack overflow on deep trees)
