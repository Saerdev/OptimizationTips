function buildDashboard(orders, tiles) {
  return tiles.map((tile) => {
    // Build the tile's query from its filters, like any search screen would.
    let matching = orders;
    if (tile.region !== null) matching = matching.filter((o) => o.region === tile.region);
    if (tile.status !== null) matching = matching.filter((o) => o.status === tile.status);
    matching = matching.filter((o) => o.createdAt >= tile.from && o.createdAt < tile.to);

    if (!tile.byMonth) {
      const totalCents = matching.reduce((sum, o) => sum + o.amountCents, 0);
      return { title: tile.title, totalCents, monthsCents: [] };
    }

    // One bar per month: group the matches by how many months after `from` they fall.
    const monthsCents = new Array(tile.monthCount).fill(0);
    const byMonth = Map.groupBy(matching, (o) =>
      (o.createdAt.getUTCFullYear() - tile.from.getUTCFullYear()) * 12 +
      o.createdAt.getUTCMonth() - tile.from.getUTCMonth());
    for (const [month, group] of byMonth) {
      monthsCents[month] = group.reduce((sum, o) => sum + o.amountCents, 0);
    }

    const totalCents = monthsCents.reduce((sum, cents) => sum + cents, 0);
    return { title: tile.title, totalCents, monthsCents };
  });
}
