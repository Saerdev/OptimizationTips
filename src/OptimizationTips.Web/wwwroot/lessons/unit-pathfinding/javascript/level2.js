const DIRECTIONS = [[0, -1], [1, 0], [0, 1], [-1, 0]];

// JavaScript has no priority queue built in, so here's a small binary min-heap.
// The cheapest item is always at items[0]; push and pop move one item up or down
// the tree, which takes O(log n) swaps.
class MinHeap {
  constructor() {
    this.items = []; // { priority, value }
  }

  get size() {
    return this.items.length;
  }

  push(value, priority) {
    const items = this.items;
    items.push({ priority, value });
    let i = items.length - 1;
    while (i > 0) {
      const parent = (i - 1) >> 1;
      if (items[parent].priority <= items[i].priority) break;
      [items[parent], items[i]] = [items[i], items[parent]];
      i = parent;
    }
  }

  pop() {
    const items = this.items;
    const top = items[0];
    const last = items.pop();
    if (items.length > 0) {
      items[0] = last;
      let i = 0;
      while (true) {
        const left = 2 * i + 1;
        const right = left + 1;
        let smallest = i;
        if (left < items.length && items[left].priority < items[smallest].priority) smallest = left;
        if (right < items.length && items[right].priority < items[smallest].priority) smallest = right;
        if (smallest === i) break;
        [items[smallest], items[i]] = [items[i], items[smallest]];
        i = smallest;
      }
    }
    return top;
  }
}

function findPaths(map, orders) {
  return orders.map((order) => findPath(map, order));
}

// Still Dijkstra, with data structures made for the two questions it keeps asking:
// "which open tile is cheapest?" and "have I seen this tile?"
function findPath(map, order) {
  const key = (x, y) => `${x},${y}`;
  const startKey = key(order.from.x, order.from.y);
  const goalKey = key(order.to.x, order.to.y);

  const open = new MinHeap();        // cheapest first, O(log n)
  const bestCost = new Map();        // key -> cheapest known cost
  const cameFrom = new Map();        // key -> { x, y } of the tile we came from
  const closed = new Set();          // finished tiles, O(1) lookups

  open.push({ x: order.from.x, y: order.from.y }, 0);
  bestCost.set(startKey, 0);

  while (open.size > 0) {
    const { value: current, priority: cost } = open.pop();
    const currentKey = key(current.x, current.y);
    // A tile can be in the heap more than once (we add it again when we find a cheaper
    // way, instead of updating it). Only the first, cheapest copy counts.
    if (closed.has(currentKey)) continue;
    closed.add(currentKey);

    if (currentKey === goalKey) {
      return { unitId: order.unitId, cost, steps: buildPath(cameFrom, current, startKey) };
    }

    for (const [dx, dy] of DIRECTIONS) {
      const x = current.x + dx;
      const y = current.y + dy;
      if (!inBounds(map, x, y) || !isWalkable(map, x, y)) continue;
      const nextKey = key(x, y);
      if (closed.has(nextKey)) continue;

      const nextCost = cost + stepCost(map, x, y);
      const known = bestCost.get(nextKey);
      if (known !== undefined && known <= nextCost) continue;

      bestCost.set(nextKey, nextCost);
      cameFrom.set(nextKey, current);
      open.push({ x, y }, nextCost);
    }
  }

  return { unitId: order.unitId, cost: -1, steps: [] }; // the goal can't be reached
}

function buildPath(cameFrom, goal, startKey) {
  const steps = [];
  let tile = goal;
  while (true) {
    steps.push({ x: tile.x, y: tile.y });
    const tileKey = `${tile.x},${tile.y}`;
    if (tileKey === startKey) break;
    tile = cameFrom.get(tileKey);
  }
  return steps.reverse();
}
