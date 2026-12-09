## The ticket

> **CHK-640:** When the carrier publishes a new rate card we re-quote shipping on every open cart, and the job now runs for minutes and delays the price update on the storefront. Logistics says their rate engine "isn't meant to be called 50,000 times in a row".

Every line in a cart ships as its own parcel, and its shipping price comes from the logistics team's `RateEngine`: give it the delivery zone, the weight bracket and the service level (economy, standard, express or overnight), and it returns a price in cents. The engine reads the carrier's rate card as published, as text, and works the answer out from the rules every time it's called. That makes it easy for logistics to update, and slow to call.

Our job loops over every open cart line and asks the engine for its price. Each call is correct. But look at what's being asked: there are only 12 zones, 14 weight brackets and 4 service levels, so there are at most **672 different questions**, and 50,000 cart lines ask them over and over.

The engine is *pure* for a given rate card: the same question always gets the same answer, and asking has no side effects. When that's true, you only need to ask each question once.

### What you'll learn

- Memoization: remembering the result of a pure function so a repeat call is a lookup
- Why a formatted string is an expensive cache key, and how to pack a composite key into one integer
- When the whole key space is small, a plain array is the fastest possible cache
- When memoization is wrong: impure calls, unbounded keys, and stale answers after the data changes
