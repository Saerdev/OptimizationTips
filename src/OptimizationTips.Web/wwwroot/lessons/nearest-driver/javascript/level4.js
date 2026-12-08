// Floating-point rounding can make a computed distance a hair smaller than the true one.
// Only skip cells when the bound beats the best distance by a clear meter.
const SAFETY_METERS = 1;

const CELL_METERS = 500;

function findNearest(drivers, requests) {
  // ---- Once per round: put every driver into a grid of roughly 500 × 500 m cells. ----

  // The grid covers every driver and every request.
  let minLat = Infinity, maxLat = -Infinity, minLon = Infinity, maxLon = -Infinity;
  for (const p of [...drivers, ...requests]) {
    minLat = Math.min(minLat, p.lat); maxLat = Math.max(maxLat, p.lat);
    minLon = Math.min(minLon, p.lon); maxLon = Math.max(maxLon, p.lon);
  }

  const metersPerDegreeLat = EARTH_RADIUS_METERS * DEGREES_TO_RADIANS;
  const cellLat = CELL_METERS / metersPerDegreeLat;
  const cellLon = CELL_METERS / (metersPerDegreeLat * Math.cos((minLat + maxLat) / 2 * DEGREES_TO_RADIANS));
  const rows = Math.floor((maxLat - minLat) / cellLat) + 1;
  const cols = Math.floor((maxLon - minLon) / cellLon) + 1;

  // East-west distances shrink towards the poles by cos(latitude). The smallest cos(latitude)
  // anywhere in the grid gives a safe lower bound for every pair of points in it.
  const minCos = Math.min(Math.cos(minLat * DEGREES_TO_RADIANS), Math.cos(maxLat * DEGREES_TO_RADIANS));

  const rowOf = (lat) => Math.min(Math.max(Math.floor((lat - minLat) / cellLat), 0), rows - 1);
  const colOf = (lon) => Math.min(Math.max(Math.floor((lon - minLon) / cellLon), 0), cols - 1);

  // Counting sort by cell: cellStart[c]..cellStart[c + 1] are the drivers in cell c,
  // stored next to each other in lats/lons/ids.
  const n = drivers.length;
  const cellOf = new Int32Array(n);
  const cellStart = new Int32Array(rows * cols + 1);
  for (let i = 0; i < n; i++) {
    cellOf[i] = rowOf(drivers[i].lat) * cols + colOf(drivers[i].lon);
    cellStart[cellOf[i] + 1]++;
  }
  for (let c = 0; c < rows * cols; c++) cellStart[c + 1] += cellStart[c];

  const lats = new Float64Array(n);
  const lons = new Float64Array(n);
  const ids = new Int32Array(n);
  const next = cellStart.slice(0, rows * cols);
  for (let i = 0; i < n; i++) {
    const slot = next[cellOf[i]]++;
    lats[slot] = drivers[i].lat;
    lons[slot] = drivers[i].lon;
    ids[slot] = drivers[i].id;
  }

  // ---- Per request: search rings of cells outwards from the request's own cell. ----
  return requests.map((request) => {
    const row0 = rowOf(request.lat);
    const col0 = colOf(request.lon);
    let bestId = 0;
    let bestMeters = Infinity;

    for (let ring = 0; ; ring++) {
      // Ring k is every cell exactly k steps away (a square outline). Anything in ring k or
      // further out lies beyond one of its four edges, so it's at least as far away as the
      // nearest edge. If even that is too far, no remaining driver can win.
      const north = row0 + ring < rows ? metersPerDegreeLat * (minLat + (row0 + ring) * cellLat - request.lat) : Infinity;
      const south = row0 - ring >= 0 ? metersPerDegreeLat * (request.lat - (minLat + (row0 - ring + 1) * cellLat)) : Infinity;
      const east = col0 + ring < cols ? eastWestMeters(minLon + (col0 + ring) * cellLon - request.lon, minCos) : Infinity;
      const west = col0 - ring >= 0 ? eastWestMeters(request.lon - (minLon + (col0 - ring + 1) * cellLon), minCos) : Infinity;
      const atLeastMeters = Math.min(north, south, east, west);

      if (atLeastMeters === Infinity) break; // the ring is outside the grid: everyone has been checked
      if (ring > 0 && atLeastMeters > bestMeters + SAFETY_METERS) break;

      for (let row = row0 - ring; row <= row0 + ring; row++) {
        if (row < 0 || row >= rows) continue;
        const edgeRow = row === row0 - ring || row === row0 + ring;
        // On the top and bottom edge take every column; in between only the two sides.
        const step = edgeRow || ring === 0 ? 1 : 2 * ring;
        for (let col = col0 - ring; col <= col0 + ring; col += step) {
          if (col < 0 || col >= cols) continue;
          const cell = row * cols + col;
          for (let k = cellStart[cell]; k < cellStart[cell + 1]; k++) {
            const meters = distanceMeters(request.lat, request.lon, lats[k], lons[k]);
            if (meters < bestMeters || (meters === bestMeters && ids[k] < bestId)) {
              bestId = ids[k];
              bestMeters = meters;
            }
          }
        }
      }
    }

    return { requestId: request.id, driverId: bestId, distanceMeters: bestMeters };
  });
}

// A safe lower bound for the distance between two points in the grid that are
// `degrees` of longitude apart (from the haversine formula, using the smallest cos(latitude)).
function eastWestMeters(degrees, minCos) {
  return degrees <= 0 ? 0 : 2 * EARTH_RADIUS_METERS * minCos * Math.sin(degrees * DEGREES_TO_RADIANS / 2);
}
