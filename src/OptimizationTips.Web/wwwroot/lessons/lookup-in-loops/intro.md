## The ticket

> **ADMIN-412:** Add a "Lifetime spend" column to the customer list in the admin dashboard.

You have every customer and every order in memory (they came back from two repository calls), so the job is simple: for each customer, add up the amounts of their orders.

The first version works perfectly on your machine with the 20 customers in the seed data. It passes code review. Two months later the dashboard takes a dozen seconds to load in production, and the ticket comes back to you.

Nothing in the code *looks* expensive. There is one loop, and inside it one tidy LINQ query. The problem is what that query does **every time the loop goes around**.

### What you'll learn

- How to spot a hidden nested loop (`Where`, `First`, `Any`, `Contains`, `filter`, `find`, `includes` inside a loop)
- Why O(n × m) code is fine in testing and painful in production
- Grouping data once so each lookup is O(1)
- When a plain array beats a hash table
