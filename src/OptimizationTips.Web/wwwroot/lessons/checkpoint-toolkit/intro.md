## The ticket

> **PRICE-311:** The surge review is supposed to be on the pricing team's screens at 9:00. On busy days it isn't ready until the meeting is over. We also want to re-run it every hour on match days, which is impossible at this speed.

Every morning a job reads yesterday's ride requests from the dispatch export (one CSV line per request) and writes the **surge review**: for every zone of the city, how many requests it had, when its 30-minute demand peaked, how many minutes it was in surge, and how many trips could have been pooled. Then the 20 strongest surge moments of the day, and the total pooling opportunity.

"Surge" means the requests in the last 30 minutes are at least twice the zone's average for a 30-minute stretch. A "pool" is two completed trips with the same pickup and drop-off zone, requested within two minutes of each other: one car could have taken both.

The job was written when the service ran in one district with a few thousand rides a day. It now covers 40 zones and 20,000 requests on a normal day, more on match days. Each section is short and readable.

Everything in it is something you've seen in Foundations II.

### Your goal

Make `BuildReport` at least **20× faster** at the default size (20,000 requests) while producing **exactly the same report**, character for character. The benchmark compares your result with the starting code, so you'll know immediately if a change altered the output.

There are several problems, and they're not the same size. Measure first (time each numbered section), fix the biggest, and measure again. The reference solution is hidden until you ask for it.

### What you can use

- [Measure before you optimize](lessons/measure-first): time the sections to see which ones dominate
- [Recomputing a rolling average from scratch](lessons/moving-average): running sums over a window
- [Re-sorting everything to find the top 10](lessons/top-k-leaderboard): keeping only the best k
- [Checking every pair for overlapping bookings](lessons/overlapping-bookings): sort first, then one sweep
- [Re-adding up the org chart for every manager](lessons/org-chart-rollups): build the index once, then look things up
- [Gluing IDs into string keys](lessons/composite-keys): cheaper keys than formatted strings
- [Splitting a payments CSV into millions of strings](lessons/csv-import): parsing without allocating
- [The stress test chases pointers through a graph of tiny objects](lessons/design-objects-vs-arrays): flat arrays instead of many small objects
