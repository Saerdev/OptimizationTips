## Takeaways

- **Measure before you change anything.** A `Stopwatch` around each stage takes two minutes and tells you where the time goes. Here the two popular theories (the regex, `string.Format`) were a quarter of the job; the culprit was a one-line `Find`.
- **The whole can only speed up by the share you improved.** Fixing both suspects, a quarter of the job, bought 1.3×. Making the 73% stage 200× faster bought 10×. Start with the biggest number.
- **Measure again after every fix.** The hot spot moves. Formatting was 7% of the original job and most of what was left after the real fix, and only then was it worth trading some readability for speed.
- **Read ratios, not milliseconds.** The browser, your CPU and whatever else is running change the absolute times. "About 100 ms" holds on one machine on one day; "the last level is dozens of times faster than the first" holds everywhere. The exact ratios still shift between runtimes (the browser's interpreter finds `decimal` math and allocation especially slow), so compare levels on the same machine, not your numbers with someone else's.
- **Double n to see how the work grows.** Twice the time is linear and usually fine. Four times the time means a loop inside a loop, and it will get worse as the business grows.
- **Look at the median of several runs.** The first run pays for compilation, and a garbage collection can land on any stage. One number from one run is a hint, not a measurement.

### When *not* to bother

If the job finishes before anyone waits for it and its input won't grow, leave it alone. Measuring is cheap; optimizing costs readability and review time, as level 4 shows. And when the measurements show no stage standing out, you're usually done: the next gain is small and the code gets harder to read for it. For anything more detailed than stage timings, use a real profiler (Visual Studio's, `dotnet-trace`, or BenchmarkDotNet for micro-benchmarks) instead of sprinkling stopwatches everywhere.
