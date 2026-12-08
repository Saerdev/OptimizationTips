// The harness builds the test data and calls your solution. It's identical for every level,
// so the timings compare like with like. setup() is not timed; execute() is.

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

const MAP_SIZE = 256;   // 256 x 256 tiles
const TICK_COUNT = 30;  // a second or so of game time

// size = number of units. Most of them sit around three bases; the rest are dotted about
// the map. About one in six is on patrol and takes a step every tick; the others stand still.
// Returns { width, height, units, ticks }:
//   units[i] = { x, y, sight }: where unit i starts, and how far it can see (in tiles)
//   ticks[t] = the moves to apply at the start of tick t, before working out what's visible:
//              [{ unit, x, y }, ...]. Each unit moves at most once per tick, to a neighbouring tile.
function setup(size) {
  const nextInt = createRandom(42);
  const bases = [[48, 56], [176, 80], [112, 200]];
  const clamp = (value) => Math.min(Math.max(value, 0), MAP_SIZE - 1);

  const units = [];
  const patrolling = [];
  for (let i = 0; i < size; i++) {
    let x, y;
    if (nextInt(0, 10) < 7) {
      const home = bases[nextInt(0, bases.length)];
      x = clamp(home[0] + nextInt(-18, 19));
      y = clamp(home[1] + nextInt(-18, 19));
    } else {
      x = nextInt(0, MAP_SIZE);
      y = nextInt(0, MAP_SIZE);
    }

    // Ordinary units see 4 to 8 tiles; one in ten is a scout that sees 12.
    const sight = nextInt(0, 10) === 0 ? 12 : nextInt(4, 9);
    units.push({ x, y, sight });

    if (nextInt(0, 6) === 0) {
      let dx, dy;
      do { dx = nextInt(-1, 2); dy = nextInt(-1, 2); } while (dx === 0 && dy === 0);
      patrolling.push({ unit: i, dx, dy });
    }
  }

  // Script the patrols: one step per tick, turning back at the edge of the map.
  const xs = units.map(u => u.x);
  const ys = units.map(u => u.y);
  const ticks = [];
  for (let t = 0; t < TICK_COUNT; t++) {
    const moves = [];
    ticks.push(moves);
    if (t === 0) continue; // tick 0 is the starting position
    for (const p of patrolling) {
      if (xs[p.unit] + p.dx < 0 || xs[p.unit] + p.dx >= MAP_SIZE) p.dx = -p.dx;
      if (ys[p.unit] + p.dy < 0 || ys[p.unit] + p.dy >= MAP_SIZE) p.dy = -p.dy;
      xs[p.unit] += p.dx;
      ys[p.unit] += p.dy;
      moves.push({ unit: p.unit, x: xs[p.unit], y: ys[p.unit] });
    }
  }

  return { width: MAP_SIZE, height: MAP_SIZE, units, ticks };
}

// One entry per tick: { visible, newlyExplored, checksum }
//   visible       = tiles within sight of at least one unit
//   newlyExplored = visible tiles that had never been visible before this tick
//   checksum      = sum of (y * width + x) over the visible tiles
function execute(map) {
  return simulate(map);
}

function describe(ticks) {
  let peak = 0;
  let explored = 0;
  let checksum = 0;
  for (let i = 0; i < ticks.length; i++) {
    const t = ticks[i];
    peak = Math.max(peak, t.visible);
    explored += t.newlyExplored;
    checksum += t.checksum * ((i % 7) + 1) + t.visible;
  }
  return `${ticks.length} ticks, visible at start: ${ticks[0].visible} tiles, at end: ${ticks[ticks.length - 1].visible}, ` +
    `peak: ${peak}, explored: ${explored}, checksum ${checksum}`;
}
