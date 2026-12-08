function findNearest(drivers, requests) {
  return requests.map((request) => {
    const distanceTo = (driver) => distanceMeters(request.lat, request.lon, driver.lat, driver.lon);

    // Sort the drivers by distance to this request (closest first, ties by driver id)...
    const byDistance = [...drivers].sort((a, b) => distanceTo(a) - distanceTo(b) || a.id - b.id);

    // ...and take the first one.
    const nearest = byDistance[0];
    return { requestId: request.id, driverId: nearest.id, distanceMeters: distanceTo(nearest) };
  });
}
