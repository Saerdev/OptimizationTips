public static class Solution
{
    public static Match[] FindNearest(Driver[] drivers, RideRequest[] requests)
    {
        var matches = new Match[requests.Length];
        for (int i = 0; i < requests.Length; i++)
        {
            var request = requests[i];

            // We only want the closest driver, so remember the best one so far: one pass, no sorting.
            int bestId = 0;
            double bestMeters = double.PositiveInfinity;
            foreach (var driver in drivers)
            {
                double meters = Geo.DistanceMeters(request.Lat, request.Lon, driver.Lat, driver.Lon);
                if (meters < bestMeters || (meters == bestMeters && driver.Id < bestId))
                {
                    bestId = driver.Id;
                    bestMeters = meters;
                }
            }

            matches[i] = new Match(request.Id, bestId, bestMeters);
        }
        return matches;
    }
}
