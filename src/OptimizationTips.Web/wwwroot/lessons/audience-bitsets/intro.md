## The ticket

> **MKT-342:** The campaign builder's "estimated audience" column takes ages to load. Marketing has stopped using it and is guessing audience sizes instead.

Marketing builds campaigns out of saved **segments**: *opened an email in the last 30 days*, *lives in the EU*, *has a premium plan*, and so on. A campaign's audience is everyone who is in **all** of its segments, so "premium users in the EU who opened an email recently" is three segments AND-ed together. The dashboard lists every saved campaign, about 1,200 of them by now, with its estimated audience size, so the team can see which ideas are worth sending.

Each segment arrives as a list of user IDs from whichever service owns it: the email platform, the billing system, the geo-IP lookup. The lists are in no particular order and wildly different in size, from 1% of users ("beta tester") to 60% ("has the mobile app").

The first version does what the definition says: for each campaign, take the first segment's list, keep only the users who are also in the next segment, and the next, then count what's left. With the 500 users in the staging database it's instant. With tens of thousands of real users, 16 segments and 1,200 saved campaigns, the column takes **several seconds** to fill in, every time someone opens the page, and people close the tab before it does. Nothing in the code looks slow, though: there's one loop and one intersect per segment. The cost is in what that intersect does behind the scenes, **1,200 times over**.

### What you'll learn

- What an intersect really costs: a brand-new hash set of one side, every time you call it
- Building an index once and sharing it between queries, instead of rebuilding it per query
- Walking the **smallest** set and probing the others
- When IDs are dense and bounded, replacing hash sets with plain arrays indexed by ID
- **Bitsets**: one bit per user, so an AND of two segments handles 64 users per instruction, and `PopCount` counts them
- When *not* to use a bitset (sparse, huge ID spaces), and what roaring bitmaps do about it
