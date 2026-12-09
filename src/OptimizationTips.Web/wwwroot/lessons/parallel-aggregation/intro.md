## The ticket

> **ADS-1120:** The per-minute campaign rollup misses its window during peak hours, so advertisers' dashboards lag behind by several minutes. The box has 16 cores and the job never gets above ~3 cores' worth of useful work. Can it actually use the hardware?

Every minute the tracking pipeline hands the rollup job a batch of ad events: impressions, clicks and conversions, each with a campaign id and a cost. The job adds them up per campaign (counts and total cost), and the dashboards read the result.

Someone already parallelized it: `Parallel.For` over the events, and a `ConcurrentDictionary` so every worker can update the shared totals safely. It's correct (thread-safe collections really are safe), and on a laptop it looked faster than the plain loop. On the 16-core production box it barely improved, and CPU graphs show all the cores busy anyway.

The problem isn't the number of cores. It's that every event, on every core, touches the *same* small set of shared memory. The cores spend their time taking turns, retrying, allocating and invalidating each other's caches, instead of adding numbers.

### What you'll learn

- Why a thread-safe shared collection scales badly: contention, retries and cache-line ping-pong
- Partition, then merge: give each worker its own slice and its own accumulator, and combine once at the end
- False sharing, and why per-partition accumulators must not sit next to each other in memory
- Turning a dictionary of dense ids into a plain array, so each worker's loop is a few instructions
- Why the gain shown in your browser is only part of the story (it runs on one thread)
