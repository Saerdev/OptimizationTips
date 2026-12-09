## The ticket

> **RISK-530:** The intraday stress test is supposed to refresh every few seconds so the desks can see what a market shock would do to their books. With today's positions it takes long enough that traders have stopped looking at it. Can we make it keep up?

The risk service holds the firm's open positions in memory. Every refresh revalues each position under 12 stress scenarios ("technology −20%, euro −5%", and so on) and adds up the profit or loss per trading book.

The model is what you'd draw on a whiteboard: a `Position` belongs to a `Book` and holds an `Instrument`; an instrument has a `Currency`, a `Sector` and its latest `Quote`. Each class has the fields the business talks about, and the stress test reads like the definition: *value = quantity × price × exchange rate; apply the shocks; subtract.* It was built during the day, trade by trade and quote by quote, exactly as the events arrived.

The arithmetic per position is a handful of multiplications. What makes it slow is everything around them: where those objects ended up in memory, and how many of them the CPU has to visit to find four numbers.

### What you'll learn

- Why a graph of small objects is slow to walk, even when the code is O(n)
- What a cache miss is, and why "allocated over time" means "scattered across the heap"
- Arrays of structs with integer indexes instead of object references
- Struct of arrays: keeping the hot fields together and the cold ones out of the way
- Laying data out the way the loop reads it, and what that costs the rest of the code
