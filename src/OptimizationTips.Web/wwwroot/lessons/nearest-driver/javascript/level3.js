// Floating-point rounding can make a computed distance a hair smaller than the true one.
// Only skip a driver when the bound beats the best distance by a clear meter.
const SAFETY_METERS = 1;

function findNearest(drivers, requests) {
  // Once per round: the drivers sorted by latitude, in three typed arrays.
  const n = drivers.length;
  const byLat = [...drivers].sort((a, b) => a.lat - b.lat);
  const lats = new Float64Array(n);
  const lons = new Float64Array(n);
  const ids = new Int32Array(n);
  for (let i = 0; i < n; i++) {
    lats[i] = byLat[i].lat;
    lons[i] = byLat[i].lon;
    ids[i] = byLat[i].id;
  }

  return requests.map((request) => {
    // Start at the request's own latitude and walk outwards, north and south,
    // always taking the side whose next driver is closer in latitude.
    let north = lowerBound(lats, request.lat); // first driver with lat >= request.lat
    let south = north - 1;

    let bestId = 0;
    let bestMeters = Infinity;
    while (north < n || south >= 0) {
      const gapNorth = north < n ? lats[north] - request.lat : Infinity;
      const gapSouth = south >= 0 ? request.lat - lats[south] : Infinity;
      const goNorth = gapNorth <= gapSouth;
      const gapDegrees = goNorth ? gapNorth : gapSouth;

      // A driver can't be closer than their north-south distance alone. Every driver
      // further out on either side has an even bigger gap, so we can stop here.
      const atLeastMeters = gapDegrees * DEGREES_TO_RADIANS * EARTH_RADIUS_METERS;
      if (atLeastMeters > bestMeters + SAFETY_METERS) break;

      const k = goNorth ? north++ : south--;
      const meters = distanceMeters(request.lat, request.lon, lats[k], lons[k]);
      if (meters < bestMeters || (meters === bestMeters && ids[k] < bestId)) {
        bestId = ids[k];
        bestMeters = meters;
      }
    }
    return { requestId: request.id, driverId: bestId, distanceMeters: bestMeters };
  });
}

// Binary search: the index of the first value >= target (or values.length if there is none).
function lowerBound(values, target) {
  let low = 0;
  let high = values.length;
  while (low < high) {
    const mid = (low + high) >>> 1;
    if (values[mid] < target) low = mid + 1;
    else high = mid;
  }
  return low;
}
