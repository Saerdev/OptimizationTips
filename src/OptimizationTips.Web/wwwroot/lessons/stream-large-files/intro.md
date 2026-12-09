## The ticket

> **BILL-208:** The usage import was OOM-killed twice last night on the 2 GB worker. Billing can't close the month until the meter totals are in. Please make it work without asking for a bigger box.

Every day the platform writes a usage export: one line per metered event, with a timestamp, the customer account, the meter (`compute`, `storage`, `egress`, ...), the region and a quantity. The billing job reads the export and adds up the quantity per meter, and those totals become line items on the invoices.

The first version treats the file like a small list: read all of it, split it into lines, turn each line into a `UsageRecord`, then let LINQ group and sum. With the sample export from the ticket that's a few hundred records, and nobody thinks twice.

Then the platform grows. A day of usage is now hundreds of thousands of lines, the job's memory climbs to many times the size of the file before the first total is computed, and the garbage collector spends more time copying records around than the job spends adding numbers. The answer is a few dozen bytes per meter. Nothing about the problem needs the whole file in memory at once.

### What you'll learn

- How much memory "read it all, then process it" really costs, and how to estimate it before production does it for you
- Streaming: reading a line at a time and keeping running totals, so memory stays flat however big the file gets
- Reading fixed-size chunks of bytes into one reused buffer and parsing lines where they lie, with no decoding and no string per line
- The bookkeeping streaming needs: lines that straddle two reads, and a last line with no newline
