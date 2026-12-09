## The ticket

> **GROW-88:** The nightly "people you may know" job now takes most of the night. Product wants to run it hourly for active users. Can the graph code keep up?

Every night the job picks the users who were active that day and, for each one, finds **friends of friends**: people they aren't connected to yet, ranked by how many mutual friends they share. The top five become suggestions.

The graph was modeled the way most of us were taught: a `User` entity that knows its own `Friends` (read-only to the outside world) and is equal to another `User` when the ids match. Walking the graph is just following references, and the query reads like the definition: for each friend, for each of *their* friends, count them unless they're already a friend. A `HashSet<User>` remembers who to skip and a `Dictionary<User, int>` counts mutual friends.

It's clean, it's correct, and it was fast enough with ten thousand users. At a hundred thousand users with about 34 friends each, every query touches more than a thousand friends of friends, and every one of those touches goes through a hash table keyed by an object.

### What you'll learn

- What it costs to use objects as graph nodes and as hash keys
- Why plain int ids help, and why they don't get you all the way while every step is still a dictionary lookup
- **Handles**: dense ints `0..n-1` that index straight into arrays
- **CSR adjacency** (offsets + targets): every friend list in one flat array
- **A reused counter array**: per-query counting with no set, no dictionary, and nothing to clear but what you touched
- Where ids and handles belong: handles inside the engine, real ids at the boundary
