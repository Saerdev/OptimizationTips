function getLifetimeSpend(customers, orders) {
  // We only need a sum per customer, not the orders themselves, so keep running totals.
  const totals = new Map();

  for (const order of orders) {
    totals.set(order.customerId, (totals.get(order.customerId) ?? 0) + order.amountCents);
  }

  const result = new Array(customers.length);
  for (let i = 0; i < customers.length; i++) {
    const customer = customers[i];
    result[i] = {
      customerId: customer.id,
      name: customer.name,
      lifetimeSpendCents: totals.get(customer.id) ?? 0,
    };
  }
  return result;
}
