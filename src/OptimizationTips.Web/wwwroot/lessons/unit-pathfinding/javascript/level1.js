const DIRECTIONS = [[0, -1], [1, 0], [0, 1], [-1, 0]];

function findPaths(map, orders) {
  return orders.map((order) => findPath(map, order));
}

// Dijkstra's algorithm: always expand the cheapest tile we haven't finished yet.
function findPath(map, order) {
  // Each node: { x, y, cost (cheapest known cost from the start), parent (where we came from) }
  const open = [{ x: order.from.x, y: order.from.y, cost: 0, parent: null }];
  const closed = []; // "x,y" keys of the tiles we've finished

  while (open.length > 0) {
    // Take the cheapest tile out of the open list.
    open.sort((a, b) => a.cost - b.cost);
    const current = open.shift();

    if (current.x === order.to.x && current.y === order.to.y) {
      return { unitId: order.unitId, cost: current.cost, steps: buildPath(current) };
    }

    closed.push(`${current.x},${current.y}`);

    for (const [dx, dy] of DIRECTIONS) {
      const x = current.x + dx;
      const y = current.y + dy;
      if (!inBounds(map, x, y) || !isWalkable(map, x, y)) continue;
      if (closed.includes(`${x},${y}`)) continue; // already finished

      const cost = current.cost + stepCost(map, x, y);
      const existing = open.find((n) => n.x === x && n.y === y);
      if (!existing) {
        open.push({ x, y, cost, parent: current });
      } else if (cost < existing.cost) {
        existing.cost = cost; // found a cheaper way to a tile we'd already seen
        existing.parent = current;
      }
    }
  }

  return { unitId: order.unitId, cost: -1, steps: [] }; // the goal can't be reached
}

function buildPath(goal) {
  const steps = [];
  for (let node = goal; node !== null; node = node.parent) steps.push({ x: node.x, y: node.y });
  return steps.reverse();
}
