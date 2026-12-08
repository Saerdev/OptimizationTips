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

// Segment name and the share of users in it, in per mille (600 = 60%).
const SEGMENT_DEFINITIONS = [
  ["Has the mobile app", 600],
  ["Newsletter subscriber", 500],
  ["Logged in this week", 450],
  ["Opened an email in the last 30 days", 350],
  ["Lives in the EU", 300],
  ["Lives in North America", 250],
  ["Bought something in the last 90 days", 200],
  ["Used a discount code", 150],
  ["On a free trial", 120],
  ["Abandoned a cart", 100],
  ["Has a premium plan", 80],
  ["Left a review", 50],
  ["Churn risk", 40],
  ["Referred a friend", 30],
  ["Enterprise account", 20],
  ["Beta tester", 10],
];

const CAMPAIGN_COUNT = 1200;

// size = number of users. User ids run 1..size. Each campaign ANDs 2 to 4 segments.
// Returns { userCount, segments, campaigns }:
//   segment:  { name, userIds } (an array of ids in no particular order, each id at most once)
//   campaign: { name, segmentIndexes } (its audience is the users in ALL of these segments)
function setup(size) {
  const nextInt = createRandom(42);

  const segments = SEGMENT_DEFINITIONS.map(([name, perMille]) => {
    const userIds = [];
    for (let id = 1; id <= size; id++) {
      if (nextInt(0, 1000) < perMille) userIds.push(id);
    }

    // Each service exports its segment in its own order: shuffle.
    for (let i = userIds.length - 1; i > 0; i--) {
      const j = nextInt(0, i + 1);
      [userIds[i], userIds[j]] = [userIds[j], userIds[i]];
    }
    return { name, userIds };
  });

  const campaigns = [];
  for (let c = 0; c < CAMPAIGN_COUNT; c++) {
    const segmentCount = nextInt(2, 5);
    const picked = [];
    while (picked.length < segmentCount) {
      const index = nextInt(0, segments.length);
      if (!picked.includes(index)) picked.push(index);
    }
    campaigns.push({ name: `Campaign #${c + 1}`, segmentIndexes: picked });
  }

  return { userCount: size, segments, campaigns };
}

// One audience size per campaign, in campaign order.
function execute(data) {
  return countAudiences(data);
}

function describe(counts) {
  let largest = 0;
  let smallest = 0;
  let empty = 0;
  let total = 0;
  let checksum = 0;
  for (let i = 0; i < counts.length; i++) {
    if (counts[i] > counts[largest]) largest = i;
    if (counts[i] < counts[smallest]) smallest = i;
    if (counts[i] === 0) empty++;
    total += counts[i];
    checksum += counts[i] * ((i % 7) + 1);
  }
  return `${counts.length} campaigns, ${total} users in total, ` +
    `largest: campaign #${largest + 1} with ${counts[largest]} users, ` +
    `smallest: campaign #${smallest + 1} with ${counts[smallest]} users, ` +
    `${empty} empty, checksum ${checksum}`;
}
