// JavaScript has no built-in priority queue, but a min-heap is a few lines: an array where
// every item is <= its two children (at 2i + 1 and 2i + 2), so the smallest is always at [0].
class MinHeap {
  constructor() {
    this.items = [];
  }

  get size() {
    return this.items.length;
  }

  peek() {
    return this.items[0];
  }

  push(value) {
    const items = this.items;
    let i = items.length;
    items.push(value);
    // Sift up: move bigger parents down until the new value's spot is found.
    while (i > 0) {
      const parent = (i - 1) >> 1;
      if (items[parent] <= value) break;
      items[i] = items[parent];
      i = parent;
    }
    items[i] = value;
  }

  // Remove the smallest item and add `value` in one step (cheaper than pop + push).
  replaceTop(value) {
    const items = this.items;
    const n = items.length;
    let i = 0;
    // Sift down: move smaller children up until the new value's spot is found.
    while (true) {
      let child = 2 * i + 1;
      if (child >= n) break;
      if (child + 1 < n && items[child + 1] < items[child]) child++;
      if (items[child] >= value) break;
      items[i] = items[child];
      i = child;
    }
    items[i] = value;
  }
}

const TOP_COUNT = 10;

function trackCutoffs(scores) {
  // Holds only the 10 best scores. Its smallest item is exactly the cutoff.
  const top = new MinHeap();
  const cutoffs = new Array(scores.length);

  for (let i = 0; i < scores.length; i++) {
    const points = scores[i].points;

    if (top.size < TOP_COUNT) {
      top.push(points);         // still filling up the top 10
    } else if (points > top.peek()) {
      top.replaceTop(points);   // knock out the current 10th place
    }
    // else: not good enough for the top 10. One comparison and we're done.

    cutoffs[i] = top.peek();
  }

  return cutoffs;
}
