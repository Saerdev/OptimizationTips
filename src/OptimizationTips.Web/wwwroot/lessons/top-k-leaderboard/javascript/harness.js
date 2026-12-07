// The harness builds the test data and calls your solution. It's identical for every level,
// so the timings compare like with like. setup() is not timed; execute() is.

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

// size = number of scores that arrive during the session, one at a time, in this order.
function setup(size) {
  const nextInt = createRandom(42);

  const scores = [];
  for (let i = 0; i < size; i++) {
    scores.push({ player: `player${nextInt(1, 5000)}`, points: nextInt(0, 1_000_000) });
  }
  return scores;
}

// One cutoff per arrival: the score you had to beat to be in the top 10 at that moment.
function execute(scores) {
  return trackCutoffs(scores);
}

function describe(cutoffs) {
  let sum = 0;
  let checksum = 0;
  for (let i = 0; i < cutoffs.length; i++) {
    sum += cutoffs[i];
    checksum += cutoffs[i] * ((i % 7) + 1);
  }
  return `${cutoffs.length} arrivals, cutoff after 10: ${cutoffs[Math.min(9, cutoffs.length - 1)]}, ` +
    `final cutoff: ${cutoffs[cutoffs.length - 1]}, sum of cutoffs ${sum}, checksum ${checksum}`;
}
