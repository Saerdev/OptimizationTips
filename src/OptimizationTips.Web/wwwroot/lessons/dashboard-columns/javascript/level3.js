function buildDashboard(orders, tiles) {
  if (tiles.length === 0) return [];

  // The only days the dashboard can show: from the earliest tile start to the latest tile end.
  let windowStart = Infinity;
  let windowEnd = -Infinity;
  for (const tile of tiles) {
    windowStart = Math.min(windowStart, dayNumber(tile.from));
    windowEnd = Math.max(windowEnd, dayNumber(tile.to));
  }

  // 1. One pass over the objects: copy the four fields the tiles use into four typed arrays,
  //    and only for orders inside the window. Everything else is never looked at again.
  const n = orders.length;
  const region = new Uint8Array(n);  // a small code for the region, not the string
  const status = new Uint8Array(n);  // a small code for the status
  const day = new Int32Array(n);     // days since 1970-01-01
  const cents = new Int32Array(n);   // one order's amount fits easily in 32 bits
  const regionCodes = new Map();
  const statusCodes = new Map();
  let rows = 0;

  for (let i = 0; i < n; i++) {
    const o = orders[i];
    const d = dayNumber(o.createdAt);
    if (d < windowStart || d >= windowEnd) continue;

    region[rows] = codeFor(regionCodes, o.region);
    status[rows] = codeFor(statusCodes, o.status);
    day[rows] = d;
    cents[rows] = o.amountCents;
    rows++;
  }

  // Month number (year * 12 + month) of every day in the window, for the monthly bars.
  const monthOfDay = new Int32Array(windowEnd - windowStart);
  for (let d = 0; d < monthOfDay.length; d++) {
    const date = new Date((windowStart + d) * DAY_MS);
    monthOfDay[d] = date.getUTCFullYear() * 12 + date.getUTCMonth();
  }

  // 2. Every tile is now a tight loop over small numbers in a few typed arrays.
  return tiles.map((tile) => {
    const fromDay = dayNumber(tile.from);
    const toDay = dayNumber(tile.to);
    // -1 = any; 256 = a value with no orders at all, which matches nothing.
    const wantRegion = tile.region === null ? -1 : (regionCodes.get(tile.region) ?? 256);
    const wantStatus = tile.status === null ? -1 : (statusCodes.get(tile.status) ?? 256);
    const byMonth = tile.byMonth;
    const firstMonth = tile.from.getUTCFullYear() * 12 + tile.from.getUTCMonth();

    let totalCents = 0;
    const monthsCents = byMonth ? new Array(tile.monthCount).fill(0) : [];

    for (let i = 0; i < rows; i++) {
      const d = day[i];
      if (d < fromDay || d >= toDay) continue;
      if (wantStatus >= 0 && status[i] !== wantStatus) continue;
      if (wantRegion >= 0 && region[i] !== wantRegion) continue;

      totalCents += cents[i];
      if (byMonth) monthsCents[monthOfDay[d - windowStart] - firstMonth] += cents[i];
    }

    return { title: tile.title, totalCents, monthsCents };
  });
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
