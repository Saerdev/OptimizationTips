// The harness builds the test data and calls your solution. It's identical for every level,
// so the timings compare like with like. setup() is not timed; execute() is.

// Store IDs run 1..STORE_COUNT and product IDs 1..PRODUCT_COUNT (dense IDs from the database).
const STORE_COUNT = 20;
const PRODUCT_COUNT = 500;

// A shelf holds this many units. Every time a (store, product) pair sells another full
// shelf's worth, the warehouse has to send a restock.
const SHELF_SIZE = 100;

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

// size = number of sales in the feed, processed in this order.
// Each sale: a store sold some units of a product.
function setup(size) {
  const nextInt = createRandom(42);

  const sales = new Array(size);
  for (let i = 0; i < size; i++) {
    // Popular products (low IDs) sell much more often than the long tail.
    const r = nextInt(0, 1_000_000) / 1_000_000;
    const productId = 1 + Math.floor(r * r * PRODUCT_COUNT);
    sales[i] = { storeId: nextInt(1, STORE_COUNT + 1), productId, quantity: nextInt(1, 6) };
  }
  return sales;
}

function execute(sales) {
  return processSales(sales);
}

function describe(report) {
  return `${report.sales} sales, ${report.unitsSold} units sold, ` +
    `${report.restocks} restocks triggered, checksum ${report.checksum}`;
}
