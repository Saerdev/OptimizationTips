// The harness builds the test data and calls your solution. It's identical for every level,
// so the timings compare like with like. setup() is not timed; execute() is.

const MAP_WIDTH = 160;
const MAP_HEIGHT = 120;

// The player drags a box around up to 40 units at a time and right-clicks a destination.
const UNITS_PER_GROUP = 40;

// What it costs to step ONTO a tile. Units move one tile at a time, north, east, south or west.
// Walls can't be entered at all.
const STEP_COST = { grass: 1, forest: 3, swamp: 5 };

// map = { width, height, tiles }, where tiles[y][x] is 'grass', 'forest', 'swamp' or 'wall'.
function inBounds(map, x, y) {
  return x >= 0 && y >= 0 && x < map.width && y < map.height;
}

function isWalkable(map, x, y) {
  return map.tiles[y][x] !== 'wall';
}

function stepCost(map, x, y) {
  return STEP_COST[map.tiles[y][x]];
}

// Small seeded PRNG (mulberry32) so every run gets the same data.
function createRandom(seed) {
  return function nextInt(min, maxExclusive) {
    seed = (seed + 0x6d2b79f5) | 0;
    let t = Math.imul(seed ^ (seed >>> 15), 1 | seed);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    const r = ((t ^ (t >>> 14)) >>> 0) / 4294967296;
    return min + Math.floor(r * (maxExclusive - min));
  };
}

function buildMap(nextInt) {
  const tiles = [];
  for (let y = 0; y < MAP_HEIGHT; y++) tiles.push(new Array(MAP_WIDTH).fill('grass'));

  function blob(terrain, radius) {
    const cx = nextInt(0, MAP_WIDTH);
    const cy = nextInt(0, MAP_HEIGHT);
    for (let x = cx - radius; x <= cx + radius; x++) {
      for (let y = cy - radius; y <= cy + radius; y++) {
        const dx = x - cx;
        const dy = y - cy;
        if (x >= 0 && y >= 0 && x < MAP_WIDTH && y < MAP_HEIGHT &&
          dx * dx + dy * dy <= radius * radius && nextInt(0, 100) < 85) {
          tiles[y][x] = terrain;
        }
      }
    }
  }

  for (let i = 0; i < 60; i++) blob('forest', nextInt(2, 7));
  for (let i = 0; i < 20; i++) blob('swamp', nextInt(2, 5));

  // Cliffs and ruined walls: straight runs, some of them with a gap to walk through.
  for (let i = 0; i < 90; i++) {
    const horizontal = nextInt(0, 2) === 0;
    const length = nextInt(5, 21);
    const x = nextInt(0, MAP_WIDTH);
    const y = nextInt(0, MAP_HEIGHT);
    const gap = nextInt(0, 3) === 0 ? nextInt(1, length - 2) : -1;
    for (let k = 0; k < length; k++) {
      if (k === gap || k === gap + 1) continue;
      const wx = horizontal ? x + k : x;
      const wy = horizontal ? y : y + k;
      if (wx < MAP_WIDTH && wy < MAP_HEIGHT) tiles[wy][wx] = 'wall';
    }
  }

  return { width: MAP_WIDTH, height: MAP_HEIGHT, tiles };
}

// size = number of units ordered to move, in groups of 40. The map is the same at every size:
// 160 × 120 tiles of grass with forests, swamps and stretches of wall (cliffs, ruins).
// Players click somewhere on the screen they're looking at, so goals are 20 to 45 tiles away.
// Returns { map, orders: [{ unitId, from: { x, y }, to: { x, y } }] }.
function setup(size) {
  const nextInt = createRandom(42);
  const map = buildMap(nextInt);

  function randomWalkable(minX, minY, maxX, maxY) {
    minX = Math.max(minX, 0); minY = Math.max(minY, 0);
    maxX = Math.min(maxX, map.width - 1); maxY = Math.min(maxY, map.height - 1);
    while (true) {
      const x = nextInt(minX, maxX + 1);
      const y = nextInt(minY, maxY + 1);
      if (isWalkable(map, x, y)) return { x, y };
    }
  }

  const orders = [];
  while (orders.length < size) {
    // Where the group stands, and where the player clicked.
    const center = randomWalkable(4, 4, map.width - 5, map.height - 5);
    let goal;
    do {
      goal = randomWalkable(center.x - 45, center.y - 45, center.x + 45, center.y + 45);
    } while (Math.abs(goal.x - center.x) + Math.abs(goal.y - center.y) < 20 ||
             Math.abs(goal.x - center.x) + Math.abs(goal.y - center.y) > 45);

    // The units in the box, each on its own tile near the center.
    const taken = new Set();
    for (let i = 0; i < UNITS_PER_GROUP && orders.length < size; i++) {
      let start;
      do {
        start = randomWalkable(center.x - 4, center.y - 4, center.x + 4, center.y + 4);
      } while (taken.has(`${start.x},${start.y}`));
      taken.add(`${start.x},${start.y}`);
      orders.push({ unitId: 1001 + orders.length, from: start, to: { x: goal.x, y: goal.y } });
    }
  }

  return { map, orders };
}

// One path per order, in order: { unitId, cost, steps: [{ x, y }, ...] }. steps runs from the
// unit's tile to the goal (both included); cost is the sum of stepCost over every tile after
// the first. cost is -1 and steps is empty when the goal can't be reached. Several routes can
// share the cheapest cost; any of them is fine.
function execute(commands) {
  return findPaths(commands.map, commands.orders);
}

function describe(paths) {
  let reachable = 0;
  let longest = 0;
  let broken = 0;
  let totalCost = 0;
  let checksum = 0;
  for (let i = 0; i < paths.length; i++) {
    const p = paths[i];
    checksum += (p.cost + 1) * ((i % 7) + 1) + p.unitId;
    if (p.cost < 0) continue;
    reachable++;
    totalCost += p.cost;
    if (p.cost > paths[longest].cost) longest = i;
    // Every step must go to a neighbouring tile.
    for (let s = 1; s < p.steps.length; s++) {
      if (Math.abs(p.steps[s].x - p.steps[s - 1].x) + Math.abs(p.steps[s].y - p.steps[s - 1].y) !== 1) {
        broken++;
        break;
      }
    }
  }
  const far = paths[longest];
  return `${paths.length} units, ${reachable} can reach their goal, total path cost ${totalCost}, ` +
    `longest: unit #${far.unitId} at cost ${far.cost}, checksum ${checksum}` +
    (broken > 0 ? `, ${broken} BROKEN PATHS` : '');
}
