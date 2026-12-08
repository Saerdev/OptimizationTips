// The harness builds the test data and calls your solution. It's identical for every level,
// so the timings compare like with like. setup() is not timed; execute() is.

// Positions are GPS coordinates in degrees: lat (north-south), lon (east-west).
const EARTH_RADIUS_METERS = 6_371_000;
const DEGREES_TO_RADIANS = Math.PI / 180;

// Great-circle distance (haversine formula). Every level uses this exact function to measure
// the final distance, so all levels agree to the last bit.
function distanceMeters(lat1, lon1, lat2, lon2) {
  const dLat = (lat2 - lat1) * DEGREES_TO_RADIANS;
  const dLon = (lon2 - lon1) * DEGREES_TO_RADIANS;
  const sinLat = Math.sin(dLat / 2);
  const sinLon = Math.sin(dLon / 2);
  const h = sinLat * sinLat +
    Math.cos(lat1 * DEGREES_TO_RADIANS) * Math.cos(lat2 * DEGREES_TO_RADIANS) * sinLon * sinLon;
  return 2 * EARTH_RADIUS_METERS * Math.asin(Math.sqrt(Math.min(1, h)));
}

// Drivers online in the city at the same time.
const DRIVER_COUNT = 3000;

// Small seeded PRNG (mulberry32) so every run gets the same data. Returns a float in [0, 1).
function createRandom(seed) {
  return function next() {
    seed = (seed + 0x6d2b79f5) | 0;
    let t = Math.imul(seed ^ (seed >>> 15), 1 | seed);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

// size = number of ride requests in the round. The city is about 30 × 30 km around
// (52.37° N, 4.90° E). Drivers and riders gather around a few busy spots (station, airport,
// nightlife), the rest are spread over the whole city.
// Returns { drivers: [{ id, lat, lon }], requests: [{ id, lat, lon }] }.
function setup(size) {
  const random = createRandom(42);
  const hotspots = [[52.379, 4.900], [52.309, 4.762], [52.364, 4.883], [52.338, 4.872], [52.398, 4.932]];

  function randomPosition(hotspotShare) {
    let lat, lon;
    if (random() < hotspotShare) {
      const [spotLat, spotLon] = hotspots[Math.floor(random() * hotspots.length)];
      // Roughly normal, within about 3 km of the spot.
      lat = spotLat + (random() + random() + random() - 1.5) * 0.018;
      lon = spotLon + (random() + random() + random() - 1.5) * 0.03;
    } else {
      lat = 52.37 + (random() - 0.5) * 0.27; // 30 km north-south
      lon = 4.90 + (random() - 0.5) * 0.44;  // 30 km east-west
    }
    // GPS fixes come with 6 decimals (about 10 cm).
    return [Math.round(lat * 1e6) / 1e6, Math.round(lon * 1e6) / 1e6];
  }

  const drivers = new Array(DRIVER_COUNT);
  for (let i = 0; i < DRIVER_COUNT; i++) {
    const [lat, lon] = randomPosition(0.3);
    drivers[i] = { id: i + 1, lat, lon };
  }

  const requests = new Array(size);
  for (let i = 0; i < size; i++) {
    const [lat, lon] = randomPosition(0.5);
    requests[i] = { id: 100_001 + i, lat, lon };
  }

  return { drivers, requests };
}

// Returns one match per request, in request order: { requestId, driverId, distanceMeters }.
function execute(round) {
  return findNearest(round.drivers, round.requests);
}

function describe(matches) {
  let totalMeters = 0;
  let checksum = 0;
  let farthest = 0;
  for (let i = 0; i < matches.length; i++) {
    const meters = Math.round(matches[i].distanceMeters);
    totalMeters += meters;
    if (matches[i].distanceMeters > matches[farthest].distanceMeters) farthest = i;
    checksum += matches[i].driverId * ((i % 7) + 1) + meters;
  }
  const far = matches[farthest];
  return `${matches.length} requests, average pickup ${Math.floor(totalMeters / matches.length)} m, ` +
    `farthest: request #${far.requestId} -> driver #${far.driverId} at ${Math.round(far.distanceMeters)} m, ` +
    `checksum ${checksum}`;
}
