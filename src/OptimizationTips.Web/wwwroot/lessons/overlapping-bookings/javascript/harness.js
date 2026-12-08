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

const ROOM_COUNT = 12;
const MINUTE = 60 * 1000;
const DAY = 24 * 60 * MINUTE;

// size = number of bookings, spread over 12 meeting rooms. The calendar window grows
// with the size (about 2 bookings per room per day), like a longer export would.
//
// A booking holds its room from start (inclusive) up to end (exclusive): [start, end).
// Times are epoch milliseconds. A 10:00-11:00 booking and an 11:00-12:00 booking in the
// same room do NOT overlap.
function setup(size) {
  const nextInt = createRandom(42);

  const rooms = [];
  for (let r = 0; r < ROOM_COUNT; r++) {
    rooms.push(`Room ${Math.floor(r / 4) + 1}.${String((r % 4) + 1).padStart(2, "0")}`); // "Room 1.01" ... "Room 3.04"
  }

  const days = Math.max(1, Math.floor(size / (ROOM_COUNT * 2)));
  const firstDay = Date.UTC(2026, 0, 5);

  const bookings = [];
  for (let id = 1; id <= size; id++) {
    const start = firstDay + nextInt(0, days) * DAY
      + (8 * 60 + nextInt(0, 36) * 15) * MINUTE;            // 08:00 to 16:45, on the quarter hour
    const end = start + (nextInt(0, 8) + 1) * 15 * MINUTE;  // 15 minutes to 2 hours
    bookings.push({ id, room: rooms[nextInt(0, ROOM_COUNT)], start, end });
  }
  return bookings;
}

// The ids of every booking that overlaps at least one other booking in the same room, in any order.
function execute(bookings) {
  return findConflicts(bookings);
}

function describe(conflictIds) {
  // Sort a copy, so levels that find the same conflicts in a different order still agree.
  const ids = [...conflictIds].sort((a, b) => a - b);

  let checksum = 0;
  for (let i = 0; i < ids.length; i++) {
    checksum += ids[i] * ((i % 7) + 1);
  }

  return ids.length === 0
    ? "0 conflicting bookings"
    : `${ids.length} conflicting bookings, lowest id ${ids[0]}, highest id ${ids[ids.length - 1]}, checksum ${checksum}`;
}
