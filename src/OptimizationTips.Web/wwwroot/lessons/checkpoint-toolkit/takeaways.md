## Takeaways

- **Two quadratic-looking costs hid in plain sight.** "Every pair in the zone" and "every minute, re-add the window" both read like the definition of the problem, and both do far more work than the answer needs.
- **Some problems overlap.** The rolling window was slow for two reasons at once (a string key per minute, and re-adding 30 minutes). Fixing either one removed most of the cost, and the second fix then saved much less on its own. Measure again after every fix: the order you fix things in changes what each fix appears to be worth.
- **Look up what you can index.** Zones, minutes and routes are small, dense ranges. An `int[]` indexed by `zone * 1440 + minute` beats any dictionary, and needs no key at all.
- **Sort, then the neighbours are next to each other.** Once a route's trips are in time order, "within two minutes" is a window that only moves forward.
- **Parsing is the floor.** After the other fixes, reading 20,000 lines is most of what's left, so that's where allocations and general-purpose parsers are worth removing.
- **Check what the library already does.** `OrderBy(...).Take(k)` is a partial sort in .NET. The obvious suspect was the smallest cost in the job.

### When *not* to bother

For one district with a few thousand rides, the starting code runs in a few milliseconds and is easier to read than the reference. If the job only had to make the 9:00 meeting, fixing pooling and the rolling window (about 20 lines changed) would already have removed most of the time.
