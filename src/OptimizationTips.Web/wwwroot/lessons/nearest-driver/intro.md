## The ticket

> **DISPATCH-731:** On Friday evenings riders wait several seconds before the app even says "Looking for a driver…". Matching has to keep up with the requests, not fall behind them.

Every couple of seconds the dispatch service takes the ride requests that came in and, for each one, finds the **nearest available driver**. Drivers report their GPS position (latitude and longitude) a few times a minute, and "nearest" means the real distance over the Earth's surface, the **great-circle distance**, computed with the haversine formula. The city is about 30 km across, with 3,000 drivers online on a busy evening.

The first version came straight from the definition: for each request, sort all the drivers by their distance to it, and take the first one. With 20 test drivers on a laptop it was instant, and the answers were right.

With 3,000 drivers and a Friday-evening queue of requests it's anything but. Each request sorts the entire fleet, and every comparison inside that sort calls the haversine formula, which is a handful of sines, cosines, a square root and an arcsine, **twice**. The service spends its time doing trigonometry on drivers on the other side of the city.

### What you'll learn

- Why sorting is the wrong tool for finding one minimum, and what a sort with an expensive comparison really costs
- What makes trigonometry expensive, and how to avoid most of it
- **Safe lower bounds**: cheap tests that prove a driver can't win, so you can skip them without changing a single answer
- Spatial indexes: a uniform grid, and how it compares to k-d trees, R-trees, geohashes, PostGIS and Redis GEO
