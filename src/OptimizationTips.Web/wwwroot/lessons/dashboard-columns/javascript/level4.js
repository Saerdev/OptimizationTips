function buildDashboard(orders, tiles) {
  if (tiles.length === 0) return [];

  let windowStart = Infinity;
  let windowEnd = -Infinity;
  for (const tile of tiles) {
    windowStart = Math.min(windowStart, dayNumber(tile.from));
    windowEnd = Math.max(windowEnd, dayNumber(tile.to));
  }
  const windowDays = windowEnd - windowStart;

  // 1. One pass over the objects, adding every order straight into a small table:
  //    totals[region][status] is a Float64Array of cents per day (slot d + 1 holds day d).
  const regionCodes = new Map();
  const statusCodes = new Map();
  const totals = [];
  for (let i = 0; i < orders.length; i++) {
    const o = orders[i];
    const d = dayNumber(o.createdAt) - windowStart;
    if (d < 0 || d >= windowDays) continue;

    const r = codeFor(regionCodes, o.region);
    const s = codeFor(statusCodes, o.status);
    const byStatus = totals[r] ?? (totals[r] = []);
    const cents = byStatus[s] ?? (byStatus[s] = new Float64Array(windowDays + 1));
    cents[d + 1] += o.amountCents;
  }

  // 2. Prefix sums over the days: afterwards, slot k holds the total of days 0 .. k-1.
  //    So the total for days [from, to) is cents[to] - cents[from]: two reads, whatever the range.
  for (const byStatus of totals) {
    for (const cents of byStatus) {
      if (!cents) continue;
      for (let k = 1; k <= windowDays; k++) cents[k] += cents[k - 1];
    }
  }

  // 3. Every tile is now a handful of subtractions. The orders are never touched again.
  return tiles.map((tile) => {
    // Which regions and statuses to add up: one of each, or all of them. (-1 = a value with no orders.)
    const regions = tile.region === null ? [...regionCodes.values()] : [regionCodes.get(tile.region) ?? -1];
    const statuses = tile.status === null ? [...statusCodes.values()] : [statusCodes.get(tile.status) ?? -1];

    const sumDays = (from, to) => {
      const fromSlot = dayNumber(from) - windowStart;
      const toSlot = dayNumber(to) - windowStart;
      let sum = 0;
      for (const r of regions) {
        for (const s of statuses) {
          const cents = totals[r]?.[s];
          if (cents) sum += cents[toSlot] - cents[fromSlot];
        }
      }
      return sum;
    };

    if (!tile.byMonth) {
      return { title: tile.title, totalCents: sumDays(tile.from, tile.to), monthsCents: [] };
    }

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
