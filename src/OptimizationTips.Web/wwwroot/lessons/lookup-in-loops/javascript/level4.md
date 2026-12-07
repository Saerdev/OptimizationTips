### When keys are small integers, use an array

A `Map` still hashes each key and follows a pointer to its entry. Customer IDs from a database are **dense** (1, 2, 3, … roughly up to the customer count), so the ID can be used as an index directly.

`Float64Array` is a **typed array**: one contiguous block of raw numbers, all starting at `0`. Unlike a regular array it can never have holes, never changes type, and never stores a boxed value, so engines can read and write it with a single machine instruction.

An order for an unknown customer can't break it, either: writes past the end of a typed array are silently ignored.

### Know when this trick is wrong

The array is sized by the *largest* ID, not by the number of customers. Sparse IDs (UUIDs, or IDs that jump to the millions) would waste huge amounts of memory. Reach for this only when you know the key range is small, and measure. Level 3 is the right default.
