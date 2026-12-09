## The ticket

> **SUP-088:** The 7:00 support digest arrived at 7:40 again this Monday, after the weekend backlog. Team leads plan the day from it. Please make it fast enough that it doesn't matter how busy the week was.

Every morning a job reads the tickets updated in the last seven days from the helpdesk API and mails the team leads a plain-text digest: how many tickets are active, each agent's workload, the most common tags, every urgent ticket, and the tickets nobody has picked up yet.

The code was written in a hurry when the support team had three people, and it has grown a section at a time since. Each section reads clearly on its own. There are now about 260 agents, tens of thousands of tickets a week, a spam filter with hundreds of blocked senders, and a third of the tickets were migrated from the old helpdesk with priorities like `"High"` and `"P2"` instead of numbers.

Nothing here is new to you. Every slow spot is one of the habits from Foundations I.

### Your goal

Make `BuildDigest` at least **20× faster** at the default size (40,000 tickets) while producing **exactly the same digest**, character for character. The benchmark compares your result with the starting code, so you'll know immediately if a change altered the output.

There are several problems of different sizes. Measure first, fix the biggest, and measure again: the order matters less than knowing what each fix bought you. The reference solution is hidden until you ask for it.

### What you can use

- [Measure before you optimize](lessons/measure-first): time the sections to see which one dominates
- [Searching a list inside a loop](lessons/lookup-in-loops): `Find`, `Contains` and `Count(...)` inside a loop
- [Re-running a LINQ query by accident](lessons/linq-reenumeration): queries that run again every time you enumerate them
- [Counting words with a list](lessons/word-frequency): counting in one pass with a dictionary
- [Building a big string with +=](lessons/string-building): text that's copied on every append
- [Removing items from a list in a loop](lessons/remove-in-loop): `Remove` searches and shifts every time
- [Using exceptions to detect bad input](lessons/exceptions-control-flow): `try`/`catch` as an `if`
