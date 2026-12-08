## The ticket

> **PAY-412:** The nightly payments import is now the slowest step of the overnight batch, and the job's memory graph is a sawtooth. Finance wants the settled totals before the morning reconciliation.

Every night the payment provider sends a CSV export of the day's payments, one row per payment: order ID, customer ID, currency, amount and status (`settled`, `pending`, `refunded` or `failed`). The import reads the whole file into one string, adds up the **settled** amounts per currency, and hands the totals to the finance team, who compare them to the bank statement. Those totals have to match to the cent.

The first version does what most of us would do: split the text into lines, split each line into fields, parse each row into a `Payment` object, then let LINQ group and sum them. It's short, it's correct, and with the 200-row sample file it's instant.

Then the business grows. The export is now hundreds of thousands of rows, the import takes seconds, and a profiler says most of that time isn't parsing at all: it's **allocating** small strings and arrays, and the **garbage collector** cleaning them up again.

### What you'll learn

- What `Split` really allocates, and what all those short-lived objects cost the GC
- Why money must never be parsed or summed as a `double`, and what to use instead (`decimal`, or integer cents)
- Slicing lines and fields with `ReadOnlySpan<char>`: views into the original text, no copies
- Writing a small hand-rolled parser, and the trade-offs: validation, culture, error messages, and when to keep the library call
