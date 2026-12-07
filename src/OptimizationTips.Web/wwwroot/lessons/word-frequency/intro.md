## The ticket

> **INSIGHTS-233:** Product managers want a "what are customers talking about?" widget: the 10 most frequent words in this week's reviews.

The reviews arrive as one big block of text. The plan is obvious: lowercase it, split it into words, work out the distinct words, count each one, sort by count, take the top 10. Equal counts are broken alphabetically, so the widget doesn't flicker between runs. You write it in about fifteen lines, try it on a few sample reviews, and it's instant.

Then it runs against a real week of reviews and the widget's endpoint starts timing out.

Each step looks like a single, simple operation. The trouble is the step that counts: for every *distinct* word, it walks through *every* word in the text again.

### What you'll learn

- Why "find the distinct items, then count each one" is O(n × u), where u is the number of distinct words
- Counting in one pass with a dictionary / `Map`
- Cutting allocations: scanning the characters yourself instead of lowercasing and splitting the whole text
- Picking the top k without sorting everything
- Why ordinal string comparison is the right tie-breaker
