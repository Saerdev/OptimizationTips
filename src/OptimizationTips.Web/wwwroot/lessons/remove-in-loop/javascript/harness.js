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

// The solution edits the array in place, so every timed call needs a fresh copy.
const mutatesInput = true;

// size = number of orders in the batch. Roughly 1 in 4 has been cancelled.
// Money is kept in integer cents, so sums are exact.
function setup(size) {
  const nextInt = createRandom(42);

  const orders = [];
  for (let id = 1; id <= size; id++) {
    orders.push({
      id,
      customerId: nextInt(1, 5_000),
      totalCents: nextInt(500, 50_000), // $5.00 to $499.99
      isCancelled: nextInt(0, 100) < 25,
    });
  }

  return orders;
}

function execute(orders) {
  removeCancelled(orders);
  return orders;
}

function describe(orders) {
  let total = 0;
  let checksum = 0;
  let cancelledLeft = 0;
  orders.forEach((o, i) => {
    total += o.totalCents;
    checksum += o.id * ((i % 7) + 1); // position-weighted: catches reordering
    if (o.isCancelled) cancelledLeft++;
  });
  return `${orders.length} orders left (${cancelledLeft} cancelled), total ${(total / 100).toFixed(2)}, ` +
    `first #${orders[0].id}, last #${orders[orders.length - 1].id}, checksum ${checksum}`;
}
