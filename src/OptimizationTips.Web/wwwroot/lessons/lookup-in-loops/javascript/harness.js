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

// size = number of customers. Each has 10 orders on average (some have none).
// Money is kept in integer cents, so sums are exact.
function setup(size) {
  const nextInt = createRandom(42);

  const customers = [];
  for (let id = 1; id <= size; id++) {
    customers.push({ id, name: `Customer #${id}` });
  }

  const orders = [];
  for (let id = 1; id <= size * 10; id++) {
    orders.push({
      id,
      customerId: nextInt(1, size + 1),
      amountCents: nextInt(500, 50_000), // $5.00 to $499.99
    });
  }

  return { customers, orders };
}

function execute(input) {
  return getLifetimeSpend(input.customers, input.orders);
}

function describe(totals) {
  let grandTotal = 0;
  let checksum = 0;
  totals.forEach((t, i) => {
    grandTotal += t.lifetimeSpendCents;
    checksum += t.lifetimeSpendCents * ((i % 7) + 1) + t.customerId;
  });
  const first = totals[0];
  return `${totals.length} customers, grand total ${(grandTotal / 100).toFixed(2)}, ` +
    `first: ${first.name} = ${(first.lifetimeSpendCents / 100).toFixed(2)}, checksum ${checksum}`;
}
