## The ticket

> **FEED-318:** The comments panel takes over a second to appear. Users see a spinner on every article.

To show a comment thread, the backend loads the author's profile (name, avatar) for every comment from the user service, an internal HTTP API. The code loops over the comments' author IDs and awaits a call for each one. It's `async` all the way down, nothing blocks a thread, and in code review everyone agreed it was "properly asynchronous".

Each call is fast, about 20 ms. But a busy thread has 60 comments, so the page waits for 60 round trips **one after another**. Looking closer at the logs, there's a second problem: the same handful of people write most of the comments, so most of those calls fetch a profile we already asked for.

In this lesson the harness simulates the user service: every call takes 20 ms, and at most **6 requests can be in flight** at once; the rest wait in line. That limit is realistic. Browsers open about 6 HTTP/1.1 connections per host, HTTP client pools and servers cap concurrent connections, and APIs rate-limit clients that send too much at once. Firing "everything in parallel" never means *infinitely* parallel.

### What you'll learn

- Why `await` inside a loop makes requests run one at a time, even though nothing blocks
- Starting all the work first, then awaiting it together (`Task.WhenAll`, `Promise.all`)
- How a concurrency limit changes the math: n requests take about n ÷ 6 round trips, not 1
- The cheapest request is the one you don't send: de-duplicating before you fetch
