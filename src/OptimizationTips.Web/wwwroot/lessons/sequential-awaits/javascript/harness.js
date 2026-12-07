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

const LATENCY_MS = 20;
const MAX_REQUESTS_IN_FLIGHT = 6;

function sleep(ms) {
  return new Promise((resolve) => setTimeout(resolve, ms));
}

// A stand-in for the real user service's HTTP client. Every call takes LATENCY_MS, and like a
// real API (or a browser, which opens ~6 connections per host) it only works on a few requests
// at once: extra requests wait in line for a free slot.
class UserApi {
  constructor() {
    this.callCount = 0;
    this.inFlight = 0;
    this.waiting = [];
  }

  async getUser(id) {
    this.callCount++;
    await this.acquireSlot();
    try {
      await sleep(LATENCY_MS); // the network round trip
    } finally {
      this.releaseSlot();
    }
    return { id, displayName: `User #${id}` };
  }

  acquireSlot() {
    if (this.inFlight < MAX_REQUESTS_IN_FLIGHT) {
      this.inFlight++;
      return Promise.resolve();
    }
    return new Promise((resolve) => this.waiting.push(resolve));
  }

  releaseSlot() {
    const next = this.waiting.shift();
    if (next) next(); // hand our slot straight to the next request in line
    else this.inFlight--;
  }
}

// size = number of user IDs to load. Only a quarter of them are unique: the IDs come from the
// authors of recent comments, and the same few people comment a lot.
function setup(size) {
  const nextInt = createRandom(42);

  const unique = new Set();
  while (unique.size < Math.max(1, Math.floor(size / 4))) {
    unique.add(nextInt(10_000, 100_000));
  }
  const pool = [...unique];

  // Every unique ID appears at least once, the rest are repeats, all shuffled together.
  const ids = [...pool];
  while (ids.length < size) {
    ids.push(pool[nextInt(0, pool.length)]);
  }
  for (let i = ids.length - 1; i > 0; i--) {
    const j = nextInt(0, i + 1);
    [ids[i], ids[j]] = [ids[j], ids[i]];
  }

  return { userIds: ids };
}

async function execute(input) {
  const api = new UserApi();
  const profiles = await loadProfiles(input.userIds, api);
  console.log(`API calls: ${api.callCount}`);
  return profiles;
}

function describe(profiles) {
  let checksum = 0;
  for (let i = 0; i < profiles.length; i++) {
    checksum += profiles[i].id * ((i % 7) + 1);
  }
  const distinct = new Set(profiles.map((p) => p.id)).size;
  return `${profiles.length} profiles (${distinct} distinct users), ` +
    `first: ${profiles[0].displayName}, last: ${profiles[profiles.length - 1].displayName}, checksum ${checksum}`;
}
