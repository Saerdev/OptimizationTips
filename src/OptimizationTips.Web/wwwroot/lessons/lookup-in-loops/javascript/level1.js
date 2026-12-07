function getLifetimeSpend(customers, orders) {
  return customers.map((customer) => {
    // Looks like one line of work. It's actually a loop over *every* order.
    const lifetimeSpendCents = orders
      .filter((o) => o.customerId === customer.id)
      .reduce((sum, o) => sum + o.amountCents, 0);

    return { customerId: customer.id, name: customer.name, lifetimeSpendCents };
  });
}
