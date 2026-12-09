### The original: a new dataset after every step

`Dataset.cs` defines the data: a `Row` holds a `Dictionary<string, double>` of numbers and a `Dictionary<string, string>` of categories, and a `Dataset` is a `List<Row>`. `FromTable` turns the raw columns into rows; `ToMatrix` reads the model's columns out of each row, by name, into the final matrix. `Transformers.cs` has the five transformers, the `Pipeline` that runs them in order, and `FeaturePipeline.Run`.

Every transformer has the same shape: create a list, and for each row `Clone()` it, change the clone, add it to the list, return a new `Dataset`. It's immutable, so no step can break another's input; it's uniform, so steps can be added, removed or reordered; and you can stop after any step and look at the data.

### Counting per row

| Step | Copies | Dictionary operations |
|---|---|---|
| `FromTable` | 1 row, 2 dictionaries | 9 inserts |
| Impute, clip, scale | 3 rows, 6 dictionaries | 6–12 each |
| One-hot | 1 row, 2 dictionaries | 3 reads, 14 inserts, 3 removes |
| Interactions | 1 row, 2 dictionaries | 6 reads, 3 inserts |
| `ToMatrix` | | 23 reads |
| **Total** | **6 rows, 12 dictionaries** | **≈ 90**, plus every entry copied by each `Clone()` |

At the default size (25,000 rows) that's 150,000 `Row` objects, 300,000 dictionaries and over two million hash operations, each one hashing a column name like `"tenure_months"` character by character. The actual math is about 30 operations per row.

### Why it's slower than it looks

- **Copying dictionaries isn't copying an array.** `new Dictionary(other)` allocates buckets and an entry array and inserts every entry again. A row has 9 entries at the start and 23 by the end, and it's copied five times.
- **Everything stays alive.** The pipeline holds the input dataset while the step builds its output, and all the intermediate datasets are reachable until `Transform` returns. Tens of megabytes of rows survive long enough for the garbage collector to promote them to older generations, which makes each collection more expensive.
- **A dictionary row is mostly overhead.** The 23 output values are 184 bytes of doubles. The final row's dictionary is about 1 KB, and its keys are the same 23 strings in every one of the 25,000 rows.

None of this is a bug in any one step; each step is written well. The cost is in the *contract*: "take a whole dataset, return a whole new dataset of dictionaries". pandas pays the same kind of price for every intermediate DataFrame, but it at least stores each column as one NumPy array.

> **Spot it in code review:** a chain of steps that each materialize a full copy of the data (`ToList()` after each `Select`, a new DataFrame per step, a new list of records per stage) when the next step only needs one row at a time.

Press **Run** to see the timing, then move on to level 2.
