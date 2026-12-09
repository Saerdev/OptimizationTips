## The ticket

> **FIN-207:** The nightly invoice report used to finish before anyone noticed it. Since the holiday campaign it runs long enough that finance gets it late, and it will only get worse as we grow. Can someone make it fast again?

Every night a small job builds the invoice report finance imports into their spreadsheet. It does three things, one after the other:

1. **Parse** yesterday's order lines from the shop's CSV export.
2. **Match** each order line to its customer, to get the name, country and discount.
3. **Format** one fixed-width report line per order and join them into one text.

The code is short, readable and reviewed. It was fast when the shop had a few hundred customers. Now there are well over a thousand, a busy day has more than ten thousand order lines, and the job has quietly gone from "instant" to "noticeably slow".

Everyone on the team has a theory. "It's the regex in the parser, regexes are slow." "It's `string.Format`, it allocates like crazy." Both sound plausible. Both are things you *could* spend an afternoon on. This lesson is about not guessing: put a stopwatch around each stage, read the numbers, and spend your effort where the time actually goes.

This is the first lesson on the site, so it also shows you how the benchmark works and how to read it. Every lesson after this one follows the same pattern: realistic code first, then one improvement per level, each one compiled and timed right here in your browser.

### What you'll learn

- How to time the stages of a job with `Stopwatch`, and why you do that *before* changing code
- Why a big speedup in a small stage barely moves the total
- How to read this site's benchmark: median time per call, and why ratios matter more than milliseconds
- How to spot quadratic growth: double the input and watch the time quadruple
- How the hot spot moves once you fix it, so you measure again after every change
