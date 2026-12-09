### The starting code

`BuildReport` gets the export (an array of CSV lines, `tripId,requestedAt,pickupZone,dropoffZone,driverId,fareCents,status`) and the list of the city's 40 zones. It returns the report text plus three numbers for the summary line.

It works in numbered sections:

1. **Parse** each line into a `Trip`: the time of day becomes seconds since midnight, and the pickup and drop-off zone codes become positions in the zone list.
2. **Requests per zone per minute**: a dictionary from "zone|minute" to the number of requests.
3. **Rolling demand**: for every zone and every minute of the day, the requests in the 30 minutes up to that minute, and the ratio to the zone's average 30-minute demand. Each one becomes a `DemandPoint`. Along the way it tracks each zone's peak and counts its minutes in surge (ratio at least 2, and at least 20 requests).
4. **Top 20 surge moments**: the points with the highest ratio, ties broken by zone and then by minute.
5. **Pooling**: for each zone, the completed trips picked up there, and every pair of them with the same drop-off zone requested at most 120 seconds apart.
6. **The report**: a header, one line per zone, the top 20, and the pooling total.

### What has to stay the same

- The text, exactly: line order, padding, the tie-breaking in the top 20, two decimals on the ratio.
- Cancelled requests count as demand (someone wanted a car), but only completed trips can be pooled.
- The rolling window at minute `m` covers minutes `m − 29` to `m`, cut off at midnight: there's no "yesterday".
- The ratio is `demand / average`, with the average computed as in the starting code, so the doubles come out bit for bit the same.

Everything else is yours to change: the `Trip` and `DemandPoint` classes, the order of the work, how many passes you make. Press **Benchmark vs. the original** to time your version against the starting code at the same size.
