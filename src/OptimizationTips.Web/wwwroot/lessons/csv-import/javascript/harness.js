// The harness builds the test data and calls your solution. It's identical for every level,
// so the timings compare like with like. setup() is not timed; execute() is.

const CURRENCIES = ['EUR', 'USD', 'GBP', 'CHF', 'SEK', 'NOK', 'DKK', 'PLN'];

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

// size = number of payment rows in the export. The export is one big string:
//
//   orderId,customerId,currency,amount,status
//   1000001,C04821,EUR,1234.50,settled
//   1000002,C17730,USD,89.99,pending
//   ...
//
// Lines end with '\n' (the last one too). Amounts always have exactly two decimals and use
// '.' as the decimal separator. No quoted fields. About 80% of the payments are settled.
function setup(size) {
  const nextInt = createRandom(42);

  const lines = new Array(size + 2);
  lines[0] = 'orderId,customerId,currency,amount,status';
  for (let i = 0; i < size; i++) {
    // Most payments are in euros and dollars, the rest spread over a few other currencies.
    const c = nextInt(0, 20);
    const currency = CURRENCIES[c < 8 ? 0 : c < 13 ? 1 : c < 15 ? 2 : c - 12];

    // Mostly small amounts, now and then a big one: 0.50 to 4,999.99.
    const cents = nextInt(0, 10) === 0 ? nextInt(50, 500_000) : nextInt(50, 20_000);
    const amount = `${Math.floor(cents / 100)}.${String(cents % 100).padStart(2, '0')}`;

    const s = nextInt(0, 100);
    const status = s < 80 ? 'settled' : s < 90 ? 'pending' : s < 96 ? 'refunded' : 'failed';

    const customerId = 'C' + String(nextInt(0, 100_000)).padStart(5, '0');
    lines[i + 1] = `${1_000_001 + i},${customerId},${currency},${amount},${status}`;
  }
  lines[size + 1] = ''; // so join() ends the last row with '\n' too

  return lines.join('\n');
}

// Returns { rows, settled: [{ currency, payments, amountCents }] }: how many rows were read, and
// the settled payments per currency. amountCents is exact: 1234.50 EUR is 123450.
function execute(csv) {
  return importPayments(csv);
}

function describe(result) {
  const totals = [...result.settled].sort((a, b) => (a.currency < b.currency ? -1 : a.currency > b.currency ? 1 : 0));
  let payments = 0;
  let checksum = 0;
  for (let i = 0; i < totals.length; i++) {
    payments += totals[i].payments;
    checksum += totals[i].amountCents * (i + 1) + totals[i].payments;
  }
  return `${result.rows} rows, ${payments} settled: ` +
    totals.map((t) => `${t.currency} ${money(t.amountCents)}`).join(', ') +
    `, checksum ${checksum}`;
}

function money(cents) {
  return `${Math.floor(cents / 100)}.${String(cents % 100).padStart(2, '0')}`;
}
