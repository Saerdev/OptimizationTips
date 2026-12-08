public static class Solution
{
    // Floating-point rounding can make a computed distance a hair smaller than the true one.
    // Only skip cells when the bound beats the best distance by a clear meter.
    const double SafetyMeters = 1.0;

    const double CellMeters = 500;

    public static Match[] FindNearest(Driver[] drivers, RideRequest[] requests)
    {
        // ---- Once per round: put every driver into a grid of roughly 500 × 500 m cells. ----

        // The grid covers every driver and every request.
        double minLat = double.MaxValue, maxLat = double.MinValue, minLon = double.MaxValue, maxLon = double.MinValue;
        foreach (var d in drivers) Extend(d.Lat, d.Lon);
        foreach (var q in requests) Extend(q.Lat, q.Lon);
        void Extend(double lat, double lon)
        {
            minLat = Math.Min(minLat, lat); maxLat = Math.Max(maxLat, lat);
            minLon = Math.Min(minLon, lon); maxLon = Math.Max(maxLon, lon);
        }

        double metersPerDegreeLat = Geo.EarthRadiusMeters * Geo.DegreesToRadians;
        double cellLat = CellMeters / metersPerDegreeLat;
        double cellLon = CellMeters / (metersPerDegreeLat * Math.Cos((minLat + maxLat) / 2 * Geo.DegreesToRadians));
        int rows = (int)((maxLat - minLat) / cellLat) + 1;
        int cols = (int)((maxLon - minLon) / cellLon) + 1;

        // East-west distances shrink towards the poles by cos(latitude). The smallest cos(latitude)
        // anywhere in the grid gives a safe lower bound for every pair of points in it.
        double minCos = Math.Min(Math.Cos(minLat * Geo.DegreesToRadians), Math.Cos(maxLat * Geo.DegreesToRadians));

        int Row(double lat) => Math.Clamp((int)((lat - minLat) / cellLat), 0, rows - 1);
        int Col(double lon) => Math.Clamp((int)((lon - minLon) / cellLon), 0, cols - 1);

        // Counting sort by cell: cellStart[c]..cellStart[c + 1] are the drivers in cell c,
        // stored next to each other in lats/lons/ids.
        int n = drivers.Length;
        var cellOf = new int[n];
        var cellStart = new int[rows * cols + 1];
        for (int i = 0; i < n; i++)
        {
            cellOf[i] = Row(drivers[i].Lat) * cols + Col(drivers[i].Lon);
            cellStart[cellOf[i] + 1]++;
        }
        for (int c = 0; c < rows * cols; c++) cellStart[c + 1] += cellStart[c];

        var lats = new double[n];
        var lons = new double[n];
        var ids = new int[n];
        var next = cellStart[..^1];
        for (int i = 0; i < n; i++)
        {
            int slot = next[cellOf[i]]++;
            lats[slot] = drivers[i].Lat;
            lons[slot] = drivers[i].Lon;
            ids[slot] = drivers[i].Id;
        }

        // ---- Per request: search rings of cells outwards from the request's own cell. ----
        var matches = new Match[requests.Length];
        for (int r = 0; r < requests.Length; r++)
        {
            var request = requests[r];
            int row0 = Row(request.Lat), col0 = Col(request.Lon);
            int bestId = 0;
            double bestMeters = double.PositiveInfinity;

            for (int ring = 0; ; ring++)
            {
                // Ring k is every cell exactly k steps away (a square outline). Anything in ring k or
                // further out lies beyond one of its four edges, so it's at least as far away as the
                // nearest edge. If even that is too far, no remaining driver can win.
                double north = row0 + ring < rows ? metersPerDegreeLat * (minLat + (row0 + ring) * cellLat - request.Lat) : double.PositiveInfinity;
                double south = row0 - ring >= 0 ? metersPerDegreeLat * (request.Lat - (minLat + (row0 - ring + 1) * cellLat)) : double.PositiveInfinity;
                double east = col0 + ring < cols ? EastWestMeters(minLon + (col0 + ring) * cellLon - request.Lon, minCos) : double.PositiveInfinity;
                double west = col0 - ring >= 0 ? EastWestMeters(request.Lon - (minLon + (col0 - ring + 1) * cellLon), minCos) : double.PositiveInfinity;
                double atLeastMeters = Math.Min(Math.Min(north, south), Math.Min(east, west));

                if (double.IsPositiveInfinity(atLeastMeters)) break; // the ring is outside the grid: everyone has been checked
                if (ring > 0 && atLeastMeters > bestMeters + SafetyMeters) break;

                for (int row = row0 - ring; row <= row0 + ring; row++)
                {
                    if (row < 0 || row >= rows) continue;
                    bool edgeRow = row == row0 - ring || row == row0 + ring;
                    // On the top and bottom edge take every column; in between only the two sides.
                    int step = edgeRow || ring == 0 ? 1 : 2 * ring;
                    for (int col = col0 - ring; col <= col0 + ring; col += step)
                    {
                        if (col < 0 || col >= cols) continue;
                        int cell = row * cols + col;
                        for (int k = cellStart[cell]; k < cellStart[cell + 1]; k++)
                        {
                            double meters = Geo.DistanceMeters(request.Lat, request.Lon, lats[k], lons[k]);
                            if (meters < bestMeters || (meters == bestMeters && ids[k] < bestId))
                            {
                                bestId = ids[k];
                                bestMeters = meters;
                            }
                        }
                    }
                }
            }

            matches[r] = new Match(request.Id, bestId, bestMeters);
        }
        return matches;
    }

    // A safe lower bound for the distance between two points in the grid that are
    // `degrees` of longitude apart (from the haversine formula, using the smallest cos(latitude)).
    static double EastWestMeters(double degrees, double minCos) =>
        degrees <= 0 ? 0 : 2 * Geo.EarthRadiusMeters * minCos * Math.Sin(degrees * Geo.DegreesToRadians / 2);
}
