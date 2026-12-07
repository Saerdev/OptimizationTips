function removeCancelled(orders) {
  // Two positions in the same array: `read` visits every order, `write` is where the
  // next order we keep belongs. Each kept order moves at most once, straight to its final slot.
  let write = 0;
  for (let read = 0; read < orders.length; read++) {
    const order = orders[read];
    if (!order.isCancelled) {
      orders[write] = order;
      write++;
    }
  }

  // Everything from `write` onwards is left over: chop it off in one go.
  orders.length = write;
}
