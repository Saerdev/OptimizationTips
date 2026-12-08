// The harness builds the test data and calls your solution. It's identical for every level,
// so the timings compare like with like. setup() is not timed; execute() is.

// The chart shows the average latency over the 5 minutes up to and including each request.
const WINDOW_MS = 5 * 60 * 1000;

// Small seeded PRNG (mulberry32) so every run gets the same data.
function createRandom(seed) {
  return function nextInt(min, maxExclusive) {
    seed = (seed + 0x6d2b79f5) | 0;
    let t = Math.imul(seed ^ (seed >>> 15), 1 | seed);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    const r = ((t ^ (t >>> 14)) >>> 0) / 4294967296;
    return min + Math.floor(r * (maxExclusive - min));
  };
}

// size = number of requests, already in time order. Each sample is when the request finished
// (ms since the start of the chart) and how long it took. They arrive about once a second on
// average, so a 5-minute window holds roughly 300 of them.
function setup(size) {
  const nextInt = createRandom(42);

  const samples = [];
  let timestampMs = 0;
  for (let i = 0; i < size; i++) {
    timestampMs += nextInt(1, 2000);          // strictly increasing: no two requests at the same ms
    let latencyMs = nextInt(20, 120);         // a healthy request
    if (nextInt(0, 100) < 2) {
      latencyMs += nextInt(500, 3000);        // ...and the occasional slow one
    }
    samples.push({ timestampMs, latencyMs });
  }
  return samples;
}

// One value per request: the rolling average latency at that moment.
function execute(samples) {
  return rollingAverage(samples, WINDOW_MS);
}

function describe(averages) {
  // Every level divides the same whole-number sum by the same count, so the numbers are
  // identical. Rounding to 6 decimals keeps the summary readable anyway.
  let sum = 0;
  let checksum = 0;
  let peak = 0;
  for (let i = 0; i < averages.length; i++) {
    const value = Math.round(averages[i] * 1e6) / 1e6;
    sum += value;
    checksum += value * ((i % 7) + 1);
    peak = Math.max(peak, value);
  }
  return `${averages.length} points, first: ${averages[0].toFixed(3)} ms, ` +
    `last: ${averages[averages.length - 1].toFixed(3)} ms, peak: ${peak.toFixed(3)} ms, ` +
    `sum ${sum.toFixed(3)}, checksum ${checksum.toFixed(3)}`;
}
