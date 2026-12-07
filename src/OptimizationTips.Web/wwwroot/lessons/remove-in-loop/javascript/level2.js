function removeCancelled(orders) {
  // Walking backwards means removing orders[i] only moves items we've already checked,
  // so the index of everything still ahead of us stays valid. No copy, no search.
  for (let i = orders.length - 1; i >= 0; i--) {
    if (orders[i].isCancelled) {
      orders.splice(i, 1); // still shifts every item after i one slot to the left
    }
  }
}
