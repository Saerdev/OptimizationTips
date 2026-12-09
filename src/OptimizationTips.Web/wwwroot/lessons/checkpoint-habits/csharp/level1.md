### The starting code

`BuildDigest` gets three lists from the harness: the raw tickets (every field a string, as the helpdesk API returns them), the agents, and the blocked senders. It returns the digest text plus a few counts for the summary line.

It works in sections, each with a numbered comment:

1. **Convert** each `RawTicket` into a `Ticket`: the priority becomes an `int` (anything that isn't a number counts as 3, "normal") and the tags string becomes a list.
2. **Drop spam**: any ticket whose sender is on the blocked list is removed from the list of tickets.
3. **Select the active tickets** (not closed), and the urgent ones among them (priority 1), and count the unassigned ones.
4. **Workload per agent**: one line per agent, in the order of the agent list, with their active and urgent counts.
5. **Top tags**: count every tag on active tickets and list the 15 most common, ties broken alphabetically.
6. **Urgent tickets**: one line per urgent ticket with the name of the agent who has it.
7. **Waiting for an agent**: one line per unassigned active ticket.

The digest is plain text, built up section by section, and the counts at the end come from the same data.

### What has to stay the same

- The text, exactly: line order, padding, the tie-breaking in the tag list, `(unassigned)` for urgent tickets without an agent.
- Legacy priorities (`"High"`, `"P2"`, `""` and so on) count as 3.
- `Kept` is the number of tickets after removing spam, closed ones included.

You're free to change everything else: the `Ticket` and `TagCount` classes, the order of the work, how many passes you make. Press **Benchmark vs. the original** to time your version against the starting code at the same size.
