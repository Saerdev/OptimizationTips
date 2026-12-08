function processSales(sales) {
  // 20 stores x 500 products is only 10,000 possible pairs, and the IDs are dense.
  // So skip hashing entirely: one counter per pair in a typed array (40 KB), one row per store.
  // The index is exactly level 2's packed key.
  const width = PRODUCT_COUNT;
  const unitsSold = new Int32Array(STORE_COUNT * width); // every counter starts at 0

  let totalUnits = 0;
  let restocks = 0;
  let checksum = 0;

  for (let i = 0; i < sales.length; i++) {
    const sale = sales[i];

    // IDs start at 1, array indexes at 0.
    const index = (sale.storeId - 1) * width + (sale.productId - 1);

    const before = unitsSold[index];
    const after = before + sale.quantity;
    unitsSold[index] = after;

    totalUnits += sale.quantity;

    if (Math.floor(before / SHELF_SIZE) !== Math.floor(after / SHELF_SIZE)) {
      restocks++;
      checksum += (sale.storeId * 10_000 + sale.productId) * ((restocks % 7) + 1);
    }
  }

  return { sales: sales.length, unitsSold: totalUnits, restocks, checksum };
}
