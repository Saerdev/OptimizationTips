function getLifetimeSpend(customers, orders) {
  // One pass over the orders builds an index: customerId -> that customer's orders.
  const ordersByCustomer = Map.groupBy(orders, (o) => o.customerId);

  return customers.map((customer) => {
    // A hash lookup instead of a scan. Customers with no orders aren't in the Map at all.
    const customerOrders = ordersByCustomer.get(customer.id) ?? [];
    const lifetimeSpendCents = customerOrders.reduce((sum, o) => sum + o.amountCents, 0);

    return { customerId: customer.id, name: customer.name, lifetimeSpendCents };
  });
}
