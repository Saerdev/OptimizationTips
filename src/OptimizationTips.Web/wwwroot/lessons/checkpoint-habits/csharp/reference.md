### How the reference does it

The reference makes **one pass** over the raw tickets and does everything in it: skip spam, skip closed tickets, parse the priority, count per agent, count tags, and collect the urgent and waiting tickets. Then it writes the digest into one `StringBuilder`. About **4 ms** natively at 40,000 tickets, against roughly **600 ms** for the starting code: well over 100×.

Here are the fixes in order of impact. The times are what each fix saves when applied *alone* to the starting code (natively, 40,000 tickets, rounded; single runs are noisy, so treat them as sizes, not exact values).

| Fix | Saves alone | Habit |
|---|---|---|
| Count per agent in one pass | ≈ 300 ms | search in a loop, re-run query |
| Build the text with a `StringBuilder` | ≈ 100 ms | string building |
| Drop spam with one pass, not `Remove` | ≈ 80 ms | in-place compaction |
| Blocked senders in a `HashSet` | ≈ 50 ms | hash lookup |
| `TryParse` instead of `try`/`catch` | ≈ 25 ms | exception cost |
| Tag counts in a `Dictionary` | ≈ 20 ms | group once |

**1. Per-agent counts in one pass (about half the time).** `active` and `urgent` are LINQ queries, not lists. Every `active.Count(t => t.AgentId == agent.Id)` re-runs `Where(t => t.Status != "closed")` over all 36,093 kept tickets, and `urgent.Count(...)` runs *two* filters before its own. That's four scans per agent, about 32 million predicate calls for 266 agents. The reference keeps two `int[]` counters indexed by agent position and adds 1 as it meets each active ticket: one look-up per ticket, through a `Dictionary<string, int>` from agent id to position. Just adding `.ToList()` to `active` and `urgent` (so they stop re-running) saves about 240 ms on its own; counting in one pass takes the rest.

**2. `StringBuilder` instead of `+=`.** The digest ends at 259,630 characters after about 3,200 appends. Each `+=` copies everything written so far into a new string, so the job copies roughly 400 million characters to produce 260 thousand. The reference appends interpolated strings straight into one builder, with the same alignment and format specifiers, so the text is identical.

**3. Spam without `Remove`.** `tickets.Remove(ticket)` searches from the front for the ticket and then shifts every ticket after it one slot left: about 40,000 steps for each of the 3,907 spam tickets. The reference never adds spam in the first place (`continue` before anything else). In code that has to filter an existing list, `RemoveAll` does the same in one pass.

**4. A `HashSet` for blocked senders.** `BlockedSenders.Contains(from)` walks 800 addresses for every ticket that isn't spam, about 30 million string comparisons. A `HashSet<string>` built once answers each in one hash look-up.

**5. `TryParse` for priorities.** About 13,300 tickets have a legacy priority, and each throws a `FormatException` that's caught and thrown away. A throw captures a stack trace and unwinds frames; `int.TryParse` returns `false` instead. It's a small part natively, but exceptions are far slower on the WebAssembly runtime, so in the browser this fix counts for much more.

**6. Tag counts in a `Dictionary`.** Each of the ~38,000 tags on active tickets was looked up with `List.Find` among up to 400 entries. The reference uses `CollectionsMarshal.GetValueRefOrAddDefault` to add 1 to the count in a single hash look-up, and sorts the 400 entries once at the end with the same tie-breaking rule.

### Things that didn't need fixing

The urgent list still looks up the agent's name per ticket, but through the dictionary now, and only 856 times. The final sort of the tags is 400 entries. The `Split` on the tags allocates a little per ticket, but nothing in the profile points at it: at 4 ms there's no stage left that dominates, so this is a good place to stop.
