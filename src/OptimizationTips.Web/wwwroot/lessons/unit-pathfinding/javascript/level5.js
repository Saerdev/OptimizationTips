// The same typed-array heap as level 4.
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
  // ---- Once per frame: the map as one flat typed array of step costs, with a wall border. ----
  const stride = map.width + 2;
  const size = stride * (map.height + 2);
  const cost = new Int32Array(size); // 0 = wall
  for (let y = 0; y < map.height; y++) {
    for (let x = 0; x < map.width; x++) {
      if (isWalkable(map, x, y)) cost[(y + 1) * stride + x + 1] = stepCost(map, x, y);
    }
  }

  const offsets = [-stride, 1, stride, -1]; // north, east, south, west
  const tileOf = (cell) => (cell.y + 1) * stride + cell.x + 1;

  // ---- The units that were sent to the same tile share one search. ----
  const unitsByGoal = new Map(); // goal tile -> indexes into orders
  for (let i = 0; i < orders.length; i++) {
    const goal = tileOf(orders[i].to);
    let units = unitsByGoal.get(goal);
    if (!units) unitsByGoal.set(goal, units = []);
    units.push(i);
  }

  // The flow field: for every tile, the cost to walk from there to the goal, and which
  // neighbour to step onto next. Reused for every goal, with the same numbering trick.
  const costToGoal = new Int32Array(size);
  const nextStep = new Int32Array(size);
  const seenIn = new Int32Array(size);
  const closedIn = new Int32Array(size);
  const waitingIn = new Int32Array(size); // tiles where a unit of this group stands
  const open = new TileHeap(1024);

  const paths = new Array(orders.length);
  let search = 0;
  for (const [goal, units] of unitsByGoal) {
    search++;

    // Which tiles do we need answers for? Once all of them are finished, we can stop.
    let waiting = 0;
    for (const i of units) {
      const start = tileOf(orders[i].from);
      if (waitingIn[start] !== search) {
        waitingIn[start] = search;
        waiting++;
      }
    }

    // Dijkstra backwards, from the goal outwards. Walking from a neighbour onto `current`
    // costs cost[current], so that's what we add when we spread to the neighbour.
    open.clear();
    costToGoal[goal] = 0;
    seenIn[goal] = search;
    open.push(0, goal);

    while (open.size > 0 && waiting > 0) {
      const current = open.pop();
      if (closedIn[current] === search) continue;
      closedIn[current] = search;
      if (waitingIn[current] === search) waiting--;

      const nextCost = costToGoal[current] + cost[current];
      for (let d = 0; d < 4; d++) {
        const neighbour = current + offsets[d];
        if (cost[neighbour] === 0 || closedIn[neighbour] === search) continue;
        if (seenIn[neighbour] === search && costToGoal[neighbour] <= nextCost) continue;

        seenIn[neighbour] = search;
        costToGoal[neighbour] = nextCost;
        nextStep[neighbour] = current; // from there, step here
        open.push(nextCost, neighbour);
      }
    }

    // Every unit just follows the arrows downhill to the goal.
    for (const i of units) {
      const start = tileOf(orders[i].from);
      if (closedIn[start] !== search) {
        paths[i] = { unitId: orders[i].unitId, cost: -1, steps: [] }; // the goal can't be reached
        continue;
      }

      const steps = [];
      for (let tile = start; ; tile = nextStep[tile]) {
        const x = tile % stride;
        steps.push({ x: x - 1, y: (tile - x) / stride - 1 });
        if (tile === goal) break;
      }
      paths[i] = { unitId: orders[i].unitId, cost: costToGoal[start], steps };
    }
  }
  return paths;
}
