function removeCancelled(orders) {
  // Removing items from the array you're looping over skips elements,
  // so loop over a copy and remove from the original.
  [...orders].forEach((order) => {
    if (order.isCancelled) {
      const index = orders.indexOf(order); // a scan from the start...
      orders.splice(index, 1);             // ...then a shift of everything after it
    }
  });
}
