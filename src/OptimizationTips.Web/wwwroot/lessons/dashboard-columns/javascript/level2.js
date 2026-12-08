function buildDashboard(orders, tiles) {
  const results = [];
  for (const tile of tiles) {
    // Read the filter once, as plain numbers and strings, instead of through `tile` for every order.
    const from = tile.from.getTime();
    const to = tile.to.getTime();
    const region = tile.region;
    const status = tile.status;
    const byMonth = tile.byMonth;
    const firstMonth = tile.from.getUTCFullYear() * 12 + tile.from.getUTCMonth();

    let totalCents = 0;
    const monthsCents = byMonth ? new Array(tile.monthCount).fill(0) : [];

    for (let i = 0; i < orders.length; i++) {
      const o = orders[i];
      // Cheapest test first, and it rejects most orders: the date range.
      const time = o.createdAt.getTime();
      if (time < from || time >= to) continue;
      if (status !== null && o.status !== status) continue;
      if (region !== null && o.region !== region) continue;

      totalCents += o.amountCents;
      if (byMonth) {
        monthsCents[o.createdAt.getUTCFullYear() * 12 + o.createdAt.getUTCMonth() - firstMonth] += o.amountCents;
      }
    }

    results.push({ title: tile.title, totalCents, monthsCents });
  }
  return results;
}
