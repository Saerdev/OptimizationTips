// Store and product IDs are both small, so the pair fits in one number:
// one "row" of PRODUCT_COUNT numbers per store. Different pairs always give different numbers.
function packKey(storeId, productId) {
  return (storeId - 1) * PRODUCT_COUNT + (productId - 1);
}

function processSales(sales) {
  // Small integer keys: no string to build, and hashing a number is cheap.
  const unitsSold = new Map();

  let totalUnits = 0;
  let restocks = 0;
  let checksum = 0;

  for (const sale of sales) {
    const key = packKey(sale.storeId, sale.productId);

    const before = unitsSold.get(key) ?? 0;
    const after = before + sale.quantity;
    unitsSold.set(key, after);

    totalUnits += sale.quantity;

    if (Math.floor(before / SHELF_SIZE) !== Math.floor(after / SHELF_SIZE)) {
      restocks++;
      checksum += (sale.storeId * 10_000 + sale.productId) * ((restocks % 7) + 1);
    }
  }

  return { sales: sales.length, unitsSold: totalUnits, restocks, checksum };
}
