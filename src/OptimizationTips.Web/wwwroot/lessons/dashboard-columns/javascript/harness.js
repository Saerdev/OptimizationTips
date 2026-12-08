// The harness builds the test data and calls your solution. It's identical for every level,
// so the timings compare like with like. setup() is not timed; execute() is.

const REGIONS = [
  "North America", "South America", "Western Europe", "Eastern Europe",
  "Middle East", "Africa", "Asia Pacific", "Oceania",
];
const STATUSES = ["pending", "paid", "shipped", "refunded", "cancelled"];

const DAY_MS = 86_400_000;
// The cache holds three years of orders (other screens need them), 2023-01-01 up to TODAY.
// All dates are UTC.
const FIRST_DAY = Date.UTC(2023, 0, 1);
const TODAY = Date.UTC(2026, 0, 1);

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

// size = number of orders in the cache, spread over three years. The overview page shows
// 9 dashboards of 36 tiles (324 tiles), and none of them looks back further than 12 months.
// Each order, the way the API hands it back: { id, orderNumber, customerName, region, status,
// createdAt (a Date), shippedAt, amountCents, taxCents, currency, shippingCity, itemCount }.
// Money is kept in integer cents, so sums are exact.
function setup(size) {
  const nextInt = createRandom(42);
  const cities = ["Springfield", "Riverside", "Fairview", "Franklin", "Greenville", "Bristol", "Clinton", "Salem"];
  const customers = Array.from({ length: 20_000 }, (_, i) => `Customer #${i + 1}`);
  const days = (TODAY - FIRST_DAY) / DAY_MS;

  // The cache is filled channel by channel (web shop, marketplace, stores, ...) and then
  // sorted by id, so orders that are neighbours in the array were created far apart in memory.
  const ids = new Array(size);
  for (let i = 0; i < size; i++) ids[i] = i + 1;
  for (let i = size - 1; i > 0; i--) {
    const j = nextInt(0, i + 1);
    [ids[i], ids[j]] = [ids[j], ids[i]];
  }

  const orders = new Array(size);
  for (let i = 0; i < size; i++) {
    const id = ids[i];
    const createdAt = new Date(FIRST_DAY + nextInt(0, days) * DAY_MS + nextInt(0, 86_400) * 1000);
    const roll = nextInt(0, 100);
    const status = roll < 5 ? "pending"
      : roll < 25 ? "paid"
      : roll < 85 ? "shipped"
      : roll < 93 ? "refunded"
      : "cancelled";
    const amountCents = nextInt(500, 200_000); // $5.00 to $1,999.99

    orders[id - 1] = {
      id,
      orderNumber: `ORD-${String(id).padStart(7, "0")}`,
      customerName: customers[nextInt(0, customers.length)],
      region: REGIONS[Math.min(nextInt(0, 8), nextInt(0, 8))], // busier regions first
      status,
      createdAt,
      shippedAt: status === "shipped" ? new Date(createdAt.getTime() + nextInt(1, 6) * DAY_MS) : null,
      amountCents,
      taxCents: Math.round(amountCents * 0.08),
      currency: "USD",
      shippingCity: cities[nextInt(0, cities.length)],
      itemCount: nextInt(1, 8),
    };
  }

  return { orders, tiles: buildTiles() };
}

// One tile on the dashboard: revenue from the orders created in [from, to) that match.
// region === null means every region; status === null means every status.
// byMonth tiles show a bar per month (from and to are always the 1st of a month).
function buildTiles() {
  const today = new Date(TODAY);
  const daysAgo = (n) => new Date(TODAY - n * DAY_MS);
  const monthsAgo = (n) => new Date(Date.UTC(2026, -n, 1));
  const tile = (title, region, status, from, byMonth) => ({
    title,
    region,
    status,
    from,
    to: today,
    byMonth,
    monthCount: (today.getUTCFullYear() - from.getUTCFullYear()) * 12 + today.getUTCMonth() - from.getUTCMonth(),
  });

  // One dashboard per regional manager plus one for the VP of sales (all regions): 9 dashboards.
  // Each has 36 tiles: every status (and "all orders") over 6 periods. 324 tiles in total.
  const tiles = [];
  for (const region of [...REGIONS, null]) {
    for (const status of [null, ...STATUSES]) {
      const name = `${region ?? "All regions"}: ${status ?? "all orders"}`;
      tiles.push(tile(`${name}, last 7 days`, region, status, daysAgo(7), false));
      tiles.push(tile(`${name}, last 30 days`, region, status, daysAgo(30), false));
      tiles.push(tile(`${name}, last 90 days`, region, status, daysAgo(90), false));
      tiles.push(tile(`${name}, last 180 days`, region, status, daysAgo(180), false));
      tiles.push(tile(`${name}, last 12 months`, region, status, monthsAgo(12), false));
      tiles.push(tile(`${name}, by month`, region, status, monthsAgo(12), true));
    }
  }
  return tiles;
}

// One result per tile, in order: { title, totalCents, monthsCents } where monthsCents has one
// entry per month for byMonth tiles and is empty otherwise.
function execute(input) {
  return buildDashboard(input.orders, input.tiles);
}

function describe(results) {
  const dollars = (cents) => (cents / 100).toFixed(2);
  let sumOfTiles = 0;
  let checksum = 0;
  let bars = 0;
  results.forEach((r, i) => {
    sumOfTiles += r.totalCents;
    checksum += r.totalCents * ((i % 7) + 1);
    for (let m = 0; m < r.monthsCents.length; m++) checksum += r.monthsCents[m] * ((m % 5) + 1);
    bars += r.monthsCents.length;
  });
  return `${results.length} tiles, ${bars} monthly bars, sum of tiles ${dollars(sumOfTiles)}, ` +
    `"${results[0].title}" = ${dollars(results[0].totalCents)}, checksum ${checksum}`;
}
