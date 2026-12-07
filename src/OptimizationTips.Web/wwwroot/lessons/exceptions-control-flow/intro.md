## The ticket

> **INV-577:** Stock count uploads from the stores take minutes and sometimes time out. The files are only a few MB.

Once a month every store counts its shelves and uploads a CSV file: `productId,location,quantity`, one line per product. Your importer reads each line, adds the valid ones to the stock totals, and gives the store a list of line numbers it couldn't read so someone can fix them.

The files are typed up by hand in spreadsheets, and it shows. About one line in three has something wrong with it: `N/A` where a number should be, an empty cell, `12.5` boxes, `"1,200"` with a thousands separator, a missing column. That's expected, and the importer handles it correctly: bad lines are reported, good lines are imported, nothing crashes.

The trouble is *how* it decides a line is bad. Handling bad input is the importer's everyday job, but the code treats each bad line as an emergency, and emergencies are expensive.

### What you'll learn

- What actually happens when an exception is thrown, and why it's slow
- The difference between *expected* failures and *exceptional* ones
- The `TryParse` pattern, and writing your own `Try...` methods
- Parsing fields in place with `ReadOnlySpan<char>`, without `Split` or substrings
