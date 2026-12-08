// A binary min-heap of tile indexes, kept in two typed arrays side by side:
// priorities[i] and tiles[i] belong together. No objects, no garbage.
class TileHeap {
  constructor(capacity) {
    this.priorities = new Int32Array(capacity);
    this.tiles = new Int32Array(capacity);
    this.size = 0;
  }

  clear() {
    this.size = 0;
  }

  push(priority, tile) {
    if (this.size === this.tiles.length) this.grow();
    const priorities = this.priorities;
    const tiles = this.tiles;
    let i = this.size++;
    while (i > 0) {
      const parent = (i - 1) >> 1;
      if (priorities[parent] <= priority) break;
      priorities[i] = priorities[parent];
      tiles[i] = tiles[parent];
      i = parent;
    }
    priorities[i] = priority;
    tiles[i] = tile;
  }

  pop() {
    const priorities = this.priorities;
    const tiles = this.tiles;
    const top = tiles[0];
    const count = --this.size;
    const lastPriority = priorities[count];
    const lastTile = tiles[count];
    let i = 0;
    while (true) {
      let child = 2 * i + 1;
      if (child >= count) break;
      if (child + 1 < count && priorities[child + 1] < priorities[child]) child++;
      if (priorities[child] >= lastPriority) break;
      priorities[i] = priorities[child];
      tiles[i] = tiles[child];
      i = child;
    }
    priorities[i] = lastPriority;
    tiles[i] = lastTile;
    return top;
  }

  grow() {
    const priorities = new Int32Array(this.tiles.length * 2);
    const tiles = new Int32Array(this.tiles.length * 2);
    priorities.set(this.priorities);
    tiles.set(this.tiles);
    this.priorities = priorities;
    this.tiles = tiles;
  }
}

function findPaths(map, orders) {
  // ---- Once per frame: the map as one flat typed array of step costs. ----
  // Row by row, with a border of wall all around it: tile (x, y) lives at index
  // (y + 1) * stride + (x + 1), its neighbours are at index ± 1 and index ± stride,
  // and the border means we never have to check whether a neighbour is off the map.
  const stride = map.width + 2;
  const size = stride * (map.height + 2);
  const cost = new Int32Array(size); // 0 = wall
  for (let y = 0; y < map.height; y++) {
    for (let x = 0; x < map.width; x++) {
      if (isWalkable(map, x, y)) cost[(y + 1) * stride + x + 1] = stepCost(map, x, y);
    }
  }

  const offsets = [-stride, 1, stride, -1]; // north, east, south, west

  // ---- Search state, allocated once and reused by every unit. ----
  // Instead of clearing these arrays before each search, every search gets its own number.
  // A tile whose seenIn[] isn't the current search's number hasn't been reached yet.
  const bestCost = new Int32Array(size);
  const cameFrom = new Int32Array(size);
  const seenIn = new Int32Array(size);
  const closedIn = new Int32Array(size);
  const open = new TileHeap(1024);

  const paths = new Array(orders.length);
  for (let i = 0; i < orders.length; i++) {
    const order = orders[i];
    const search = i + 1;
    const goalX = order.to.x + 1;
    const goalY = order.to.y + 1;
    const start = (order.from.y + 1) * stride + order.from.x + 1;
    const goal = goalY * stride + goalX;

    open.clear();
    bestCost[start] = 0;
    seenIn[start] = search;
    open.push(Math.abs(goalX - order.from.x - 1) + Math.abs(goalY - order.from.y - 1), start);

    let found = -1;
    while (open.size > 0) {
      const current = open.pop();
      if (closedIn[current] === search) continue; // an outdated, more expensive copy
      closedIn[current] = search;

      const currentCost = bestCost[current];
      if (current === goal) {
        found = currentCost;
        break;
      }

      for (let d = 0; d < 4; d++) {
        const next = current + offsets[d];
        const step = cost[next];
        if (step === 0 || closedIn[next] === search) continue; // wall, or finished

        const nextCost = currentCost + step;
        if (seenIn[next] === search && bestCost[next] <= nextCost) continue;

        seenIn[next] = search;
        bestCost[next] = nextCost;
        cameFrom[next] = current;
        const x = next % stride;
        const y = (next - x) / stride;
        open.push(nextCost + Math.abs(goalX - x) + Math.abs(goalY - y), next);
      }
    }

    paths[i] = found < 0
      ? { unitId: order.unitId, cost: -1, steps: [] }
      : { unitId: order.unitId, cost: found, steps: buildPath(cameFrom, start, goal, stride) };
  }
  return paths;
}

function buildPath(cameFrom, start, goal, stride) {
  let length = 1;
  for (let tile = goal; tile !== start; tile = cameFrom[tile]) length++;

  const steps = new Array(length);
  for (let tile = goal, k = length - 1; k >= 0; tile = cameFrom[tile], k--) {
    const x = tile % stride;
    steps[k] = { x: x - 1, y: (tile - x) / stride - 1 };
  }
  return steps;
}
