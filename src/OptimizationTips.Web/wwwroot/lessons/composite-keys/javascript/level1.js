function processSales(sales) {
  // Units sold so far, per store and product. The key looks like "17-342".
  const unitsSold = new Map();

  let totalUnits = 0;
  let restocks = 0;
  let checksum = 0;

  for (const sale of sales) {
    // A new string for every sale, which the Map then has to hash (and compare) to find the entry.
    const key = `${sale.storeId}-${sale.productId}`;

    const before = unitsSold.get(key) ?? 0;
    const after = before + sale.quantity;
    unitsSold.set(key, after);

    totalUnits += sale.quantity;

    // Crossed into a new shelf's worth of sales? Then that shelf needs restocking.
    if (Math.floor(before / SHELF_SIZE) !== Math.floor(after / SHELF_SIZE)) {
      restocks++;
      checksum += (sale.storeId * 10_000 + sale.productId) * ((restocks % 7) + 1);
    }
  }

  return { sales: sales.length, unitsSold: totalUnits, restocks, checksum };
}
