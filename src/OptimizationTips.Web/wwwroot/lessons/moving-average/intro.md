## The ticket

> **OBS-118:** Add a "rolling 5-minute average" line to the API latency chart, so on-call can see a trend instead of a cloud of dots.

The latency chart plots one dot per request: when it finished and how long it took. The new line needs one value per dot: the average latency of all requests in the **5 minutes up to and including** that one. Requests don't arrive on a fixed schedule, so the window is defined by timestamps, not by "the last 300 samples".

The first version reads like the spec: for each request, filter the requests whose timestamp falls in its window, then average their latencies. It's two lines (`Where` + `Average`, or `filter` + `reduce`), it handles the uneven spacing correctly, and it renders instantly on the 10-minute sample data used in the pull request.

Then someone opens the chart for "last 4 hours". The page hangs for seconds. Zoom out to a day and the request times out. The data is only a few thousand points per hour; the problem is that every point of the line re-reads **all** of them.

### What you'll learn

- Why "filter the whole series for every point" is O(n²), even though each window is small
- Using the fact that the data is **sorted** to look only at the window: O(n × w)
- The **sliding window** pattern: keep a running sum, add what enters, subtract what leaves: O(n)
- Keeping a running total exact, so the fast version gives the same answer as the slow one
