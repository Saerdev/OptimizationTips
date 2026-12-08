function findNearest(drivers, requests) {
  return requests.map((request) => {
    // We only want the closest driver, so remember the best one so far: one pass, no sorting.
    let bestId = 0;
    let bestMeters = Infinity;
    for (const driver of drivers) {
      const meters = distanceMeters(request.lat, request.lon, driver.lat, driver.lon);
      if (meters < bestMeters || (meters === bestMeters && driver.id < bestId)) {
        bestId = driver.id;
        bestMeters = meters;
      }
    }
    return { requestId: request.id, driverId: bestId, distanceMeters: bestMeters };
  });
}
