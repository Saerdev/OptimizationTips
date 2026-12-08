public static class Solution
{
    // Floating-point rounding can make a computed distance a hair smaller than the true one.
    // Only skip a driver when the bound beats the best distance by a clear meter.
    const double SafetyMeters = 1.0;

    public static Match[] FindNearest(Driver[] drivers, RideRequest[] requests)
    {
        // Once per round: the drivers sorted by latitude, in three plain arrays.
        int n = drivers.Length;
        var lats = new double[n];
        var lons = new double[n];
        var ids = new int[n];
        var order = new int[n];
        for (int i = 0; i < n; i++)
        {
            lats[i] = drivers[i].Lat;
            order[i] = i;
        }
        Array.Sort(lats, order); // sorts lats, and moves order[] along with it
        for (int i = 0; i < n; i++)
        {
            lons[i] = drivers[order[i]].Lon;
            ids[i] = drivers[order[i]].Id;
        }

        var matches = new Match[requests.Length];
        for (int r = 0; r < requests.Length; r++)
        {
            var request = requests[r];

            // Start at the request's own latitude and walk outwards, north and south,
            // always taking the side whose next driver is closer in latitude.
            int north = LowerBound(lats, request.Lat); // first driver with Lat >= request.Lat
            int south = north - 1;

            int bestId = 0;
            double bestMeters = double.PositiveInfinity;
            while (north < n || south >= 0)
            {
                double gapNorth = north < n ? lats[north] - request.Lat : double.PositiveInfinity;
                double gapSouth = south >= 0 ? request.Lat - lats[south] : double.PositiveInfinity;
                bool goNorth = gapNorth <= gapSouth;
                double gapDegrees = goNorth ? gapNorth : gapSouth;

                // A driver can't be closer than their north-south distance alone. Every driver
                // further out on either side has an even bigger gap, so we can stop here.
                double atLeastMeters = gapDegrees * Geo.DegreesToRadians * Geo.EarthRadiusMeters;
                if (atLeastMeters > bestMeters + SafetyMeters) break;

                int k = goNorth ? north++ : south--;
                double meters = Geo.DistanceMeters(request.Lat, request.Lon, lats[k], lons[k]);
                if (meters < bestMeters || (meters == bestMeters && ids[k] < bestId))
                {
                    bestId = ids[k];
                    bestMeters = meters;
                }
            }

            matches[r] = new Match(request.Id, bestId, bestMeters);
        }
        return matches;
    }

    // Binary search: the index of the first value >= target (or values.Length if there is none).
    static int LowerBound(double[] values, double target)
    {
        int low = 0, high = values.Length;
        while (low < high)
        {
            int mid = (low + high) >>> 1;
            if (values[mid] < target) low = mid + 1;
            else high = mid;
        }
        return low;
    }
}
