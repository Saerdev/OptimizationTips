// The harness builds the test data and calls your solution. It's identical for every level,
// so the timings compare like with like. setup() is not timed; execute() is.

// Small seeded PRNG (mulberry32) so every run gets the same data. Returns a number in [0, 1).
function createRandom(seed) {
  return function next() {
    seed = (seed + 0x6d2b79f5) | 0;
    let t = Math.imul(seed ^ (seed >>> 15), 1 | seed);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

const FRAMES = 300;        // 5 seconds at 60 frames per second
const SAMPLE_EVERY = 30;   // record stats on frames 29, 59, 89, ...
const DT = 1 / 60;         // seconds per frame
const GRAVITY = 600;       // pixels per second², pointing down (+y)
const DRAG = 0.985;        // velocity kept per frame (air resistance)
const GROUND = 700;        // y of the floor; particles bounce off it
const BOUNCE = 0.4;        // speed kept after a bounce

// size = particles alive in a quiet moment. Three emitters (sparks, smoke, embers) keep about
// that many in the air; four big explosions each add `size` more at once.
// Returns { spawnsByFrame, maxParticles }, where spawnsByFrame[f] lists the particles created at
// the start of frame f as { x, y, vx, vy, life } (life in frames), and maxParticles is a pool
// size larger than the scene ever has alive at once.
function setup(size) {
  const random = createRandom(42);
  const nextInt = (min, maxExclusive) => min + Math.floor(random() * (maxExclusive - min));
  const explosionFrames = [40, 110, 170, 230];
  const perFrame = Math.max(1, Math.floor(size / 60)); // lifetimes average 60 frames

  const spawnsByFrame = [];
  for (let frame = 0; frame < FRAMES; frame++) {
    const spawns = [];

    for (let i = 0; i < perFrame; i++) {
      const emitterX = 200 + 440 * (i % 3);
      spawns.push({
        x: emitterX + random() * 20 - 10,
        y: 650 + random() * 10,
        vx: random() * 160 - 80,
        vy: -250 - random() * 350,
        life: nextInt(30, 91),
      });
    }

    if (explosionFrames.includes(frame)) {
      const centerX = 300 + random() * 680;
      const centerY = 250 + random() * 200;
      for (let i = 0; i < size; i++) {
        const angle = random() * 2 * Math.PI;
        const speed = 100 + random() * 700;
        spawns.push({
          x: centerX,
          y: centerY,
          vx: Math.cos(angle) * speed,
          vy: Math.sin(angle) * speed,
          life: nextInt(20, 81),
        });
      }
    }

    spawnsByFrame.push(spawns);
  }

  return { spawnsByFrame, maxParticles: size * 3 };
}

// Returns { aliveSamples (alive count every 30th frame), spawned, peakAlive,
//           checksum (sum of rounded positions every 30th frame) }.
function execute(scenario) {
  return simulate(scenario);
}

function describe(stats) {
  return `${FRAMES} frames, ${stats.spawned} spawned, peak ${stats.peakAlive} alive, ` +
    `alive every ${SAMPLE_EVERY} frames: ${stats.aliveSamples.join(" ")}, checksum ${stats.checksum}`;
}
