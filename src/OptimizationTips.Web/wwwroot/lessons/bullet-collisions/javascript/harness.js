// The harness builds the test data and calls your solution. It's identical for every level,
// so the timings compare like with like. setup() is not timed; execute() is.

// Everything is a circle. Positions are in pixels; the arena is WIDTH × HEIGHT, y grows downwards.
// Positions, velocities and radii are always whole numbers, so every level computes exactly the
// same distances.
//   bullet: { id, x, y, vx, vy, radius }          radius 3 to 6 px, id = its index in the array
//   enemy:  { id, x, y, vx, vy, radius, health }  radius 12 to 30 px
const WIDTH = 2560;
const HEIGHT = 1440;
const FRAMES = 60;        // one second of game time at 60 frames per second
const ENEMY_COUNT = 500;  // a big wave
const MAX_BULLET_RADIUS = 6;
const MAX_ENEMY_RADIUS = 30;

// Small seeded PRNG (mulberry32) so every run gets the same data. Returns a float in [0, 1).
function createRandom(seed) {
  return function next() {
    seed = (seed + 0x6d2b79f5) | 0;
    let t = Math.imul(seed ^ (seed >>> 15), 1 | seed);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

// size = number of bullets on screen. Eight turrets along the bottom edge keep firing upwards;
// a bullet that leaves the screen or hits an enemy is fired again from a turret.
// Returns the state of the battle when the wave arrives: { bullets, enemies }.
function setup(size) {
  const random = createRandom(42);
  const between = (min, max) => min + Math.floor(random() * (max - min)); // max excluded

  const bullets = new Array(size);
  for (let i = 0; i < size; i++) {
    bullets[i] = {
      id: i,
      x: between(0, WIDTH), y: between(0, HEIGHT),
      vx: between(-4, 5), vy: -between(6, 13),
      radius: between(3, 7),
    };
  }

  const enemies = new Array(ENEMY_COUNT);
  for (let i = 0; i < ENEMY_COUNT; i++) {
    const radius = between(12, 31);
    enemies[i] = {
      id: i,
      x: between(radius, WIDTH - radius), y: between(radius, HEIGHT - radius),
      vx: between(-2, 3), vy: between(-2, 3),
      radius,
      health: between(10, 41),
    };
  }
  return { bullets, enemies };
}

function execute(wave) {
  // Work on copies, so every run starts from the same wave.
  const bullets = wave.bullets.map((b) => ({ ...b }));
  const enemies = wave.enemies.map((e) => ({ ...e }));
  const hits = []; // findHits pushes { bullet, enemy } (the two ids) for every overlapping pair
  const bulletHit = new Uint8Array(bullets.length);
  const damage = new Int32Array(enemies.length);
  let totalHits = 0, busiest = 0, kills = 0, checksum = 0;

  for (let frame = 0; frame < FRAMES; frame++) {
    move(bullets, enemies, frame);

    hits.length = 0;
    findHits(bullets, enemies, hits);

    // Every overlapping pair counts once, in any order: the outcome doesn't depend on
    // the order the hits were found in.
    totalHits += hits.length;
    busiest = Math.max(busiest, hits.length);
    for (const hit of hits) {
      bulletHit[hit.bullet] = 1;
      damage[hit.enemy]++;
      checksum = (checksum + hash(frame, hit.bullet, hit.enemy)) >>> 0;
    }

    for (let i = 0; i < bullets.length; i++) {
      if (!bulletHit[i]) continue;
      bulletHit[i] = 0;
      fireBullet(bullets[i], frame);
    }
    for (let i = 0; i < enemies.length; i++) {
      if (damage[i] === 0) continue;
      enemies[i].health -= damage[i];
      damage[i] = 0;
      if (enemies[i].health <= 0) {
        kills++;
        spawnEnemy(enemies[i], frame);
      }
    }
  }
  return { frames: FRAMES, bullets: bullets.length, enemies: enemies.length, hits: totalHits, busiest, kills, checksum };
}

function describe(r) {
  return `${r.frames} frames, ${r.bullets} bullets vs ${r.enemies} enemies: ${r.hits} hits ` +
    `(average ${Math.floor(r.hits / r.frames)} per frame, busiest frame ${r.busiest}), ${r.kills} kills, ` +
    `checksum ${r.checksum.toString(16).toUpperCase().padStart(8, "0")}`;
}

function move(bullets, enemies, frame) {
  for (const b of bullets) {
    b.x += b.vx;
    b.y += b.vy;
    if (b.x < 0 || b.x >= WIDTH || b.y < 0 || b.y >= HEIGHT) fireBullet(b, frame);
  }

  for (const e of enemies) {
    e.x += e.vx;
    e.y += e.vy;
    // Bounce off the walls.
    if (e.x < e.radius || e.x > WIDTH - e.radius) {
      e.vx = -e.vx;
      e.x = Math.min(Math.max(e.x, e.radius), WIDTH - e.radius);
    }
    if (e.y < e.radius || e.y > HEIGHT - e.radius) {
      e.vy = -e.vy;
      e.y = Math.min(Math.max(e.y, e.radius), HEIGHT - e.radius);
    }
  }
}

// The game's "random" spawn table: a hash of the frame and the entity, so runs are repeatable.
function fireBullet(b, frame) {
  const h = hash(frame, b.id, 1);
  const turret = h % 8;
  b.x = 160 + turret * 320;
  b.y = HEIGHT - 40;
  b.vx = (Math.floor(h / 8) % 9) - 4;
  b.vy = -6 - (Math.floor(h / 128) % 7);
  b.radius = 3 + (Math.floor(h / 1024) % 4);
}

function spawnEnemy(e, frame) {
  const h = hash(frame, e.id, 2);
  const radius = 12 + (h % 19);
  e.radius = radius;
  e.x = radius + (Math.floor(h / 32) % 2048);
  e.y = radius;
  e.vx = (Math.floor(h / 65536) % 5) - 2;
  e.vy = 1 + (Math.floor(h / 524288) % 2);
  e.health = 10 + (Math.floor(h / 1048576) % 31);
}

// A 32-bit integer hash; returns an unsigned integer.
function hash(a, b, c) {
  let h = Math.imul(a, 0x9e3779b1) ^ Math.imul(b, 0x85ebca77) ^ Math.imul(c, 0xc2b2ae3d);
  h ^= h >>> 16;
  h = Math.imul(h, 0x7feb352d);
  h ^= h >>> 15;
  h = Math.imul(h, 0x846ca68b);
  h ^= h >>> 16;
  return h >>> 0;
}
