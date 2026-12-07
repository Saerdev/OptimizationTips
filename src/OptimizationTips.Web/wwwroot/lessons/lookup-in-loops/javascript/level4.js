function getLifetimeSpend(customers, orders) {
  // Database identity columns give small, dense IDs (1, 2, 3, ...). When that's true,
  // the ID can index an array directly: no hashing at all.
  let maxId = 0;
  for (let i = 0; i < customers.length; i++) {
    if (customers[i].id > maxId) maxId = customers[i].id;
  }

  // A typed array is one contiguous block of numbers, initialised to 0.
  const totals = new Float64Array(maxId + 1);

  for (let i = 0; i < orders.length; i++) {
    const order = orders[i];
    totals[order.customerId] += order.amountCents; // unknown IDs write nowhere (typed arrays ignore out-of-range)
  }

  const result = new Array(customers.length);
  for (let i = 0; i < customers.length; i++) {
    const customer = customers[i];
    result[i] = {
      customerId: customer.id,
      name: customer.name,
      lifetimeSpendCents: totals[customer.id],
    };
  }
  return result;
}
