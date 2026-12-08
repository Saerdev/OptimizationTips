function buildDashboard(orders, tiles) {
  if (tiles.length === 0) return [];

  let windowStart = Infinity;
  let windowEnd = -Infinity;
  for (const tile of tiles) {
    windowStart = Math.min(windowStart, dayNumber(tile.from));
    windowEnd = Math.max(windowEnd, dayNumber(tile.to));
  }
  const windowDays = windowEnd - windowStart;

  // 1. Same single pass as level 3, plus a count of orders per day of the window.
  const n = orders.length;
  const region = new Uint8Array(n);
  const status = new Uint8Array(n);
  const day = new Int32Array(n);                    // relative to windowStart this time
  const cents = new Int32Array(n);
  const regionCodes = new Map();
  const statusCodes = new Map();
  const dayStart = new Int32Array(windowDays + 1);  // will become: rows of day k are dayStart[k] .. dayStart[k + 1]
  let rows = 0;

  for (let i = 0; i < n; i++) {
    const o = orders[i];
    const d = dayNumber(o.createdAt) - windowStart;
    if (d < 0 || d >= windowDays) continue;

    region[rows] = codeFor(regionCodes, o.region);
    status[rows] = codeFor(statusCodes, o.status);
    day[rows] = d;
    cents[rows] = o.amountCents;
    rows++;
    dayStart[d + 1]++;
  }

  // 2. Sort the rows by day with a counting sort: turn the counts into start positions,
  //    then copy every row into the next free slot of its day. Two linear passes, no comparisons.
  for (let k = 1; k <= windowDays; k++) dayStart[k] += dayStart[k - 1];

  const next = dayStart.slice(0, windowDays);
  const sortedRegion = new Uint8Array(rows);
  const sortedStatus = new Uint8Array(rows);
  const sortedCents = new Int32Array(rows);
  for (let i = 0; i < rows; i++) {
    const row = next[day[i]]++;
    sortedRegion[row] = region[i];
    sortedStatus[row] = status[i];
    sortedCents[row] = cents[i];
  }

  // 3. A date range is now one contiguous block of rows: no date test per row at all.
  return tiles.map((tile) => {
    // -1 = any; 256 = a value with no orders at all, which matches nothing.
    const wantRegion = tile.region === null ? -1 : (regionCodes.get(tile.region) ?? 256);
    const wantStatus = tile.status === null ? -1 : (statusCodes.get(tile.status) ?? 256);

    const sumDays = (from, to) => sumRows(
      sortedRegion, sortedStatus, sortedCents,
      dayStart[dayNumber(from) - windowStart], dayStart[dayNumber(to) - windowStart],
      wantRegion, wantStatus);

    if (!tile.byMonth) {
      return { title: tile.title, totalCents: sumDays(tile.from, tile.to), monthsCents: [] };
    }

    // Monthly bars: each month is its own block of rows, so there's no month lookup per row either.
    const year = tile.from.getUTCFullYear();
    const month = tile.from.getUTCMonth();
    const monthsCents = new Array(tile.monthCount).fill(0);
    let totalCents = 0;
    for (let m = 0; m < monthsCents.length; m++) {
      const start = new Date(Date.UTC(year, month + m, 1));
      const end = new Date(Date.UTC(year, month + m + 1, 1));
      monthsCents[m] = sumDays(start, end);
      totalCents += monthsCents[m];
    }
    return { title: tile.title, totalCents, monthsCents };
  });
}

function sumRows(region, status, cents, first, last, wantRegion, wantStatus) {
  let sum = 0;
  for (let i = first; i < last; i++) {
    if ((wantRegion < 0 || region[i] === wantRegion) && (wantStatus < 0 || status[i] === wantStatus)) {
      sum += cents[i];
    }
  }
  return sum;
}

// Each distinct string gets the next small number: 0, 1, 2, ...
function codeFor(codes, value) {
  let code = codes.get(value);
  if (code === undefined) {
    code = codes.size;
    codes.set(value, code);
  }
  return code;
}

// Tiles start and end at midnight UTC, so comparing whole days gives the same answer as comparing Dates.
function dayNumber(date) {
  return Math.floor(date.getTime() / DAY_MS);
}
