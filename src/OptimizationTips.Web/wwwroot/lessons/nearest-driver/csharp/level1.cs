public static class Solution
{
    public static Match[] FindNearest(Driver[] drivers, RideRequest[] requests)
    {
        var matches = new Match[requests.Length];
        for (int i = 0; i < requests.Length; i++)
        {
            var request = requests[i];

            // Sort the drivers by distance to this request (closest first, ties by driver ID)...
            var byDistance = new List<Driver>(drivers);
            byDistance.Sort((a, b) =>
            {
                double distanceA = Geo.DistanceMeters(request.Lat, request.Lon, a.Lat, a.Lon);
                double distanceB = Geo.DistanceMeters(request.Lat, request.Lon, b.Lat, b.Lon);
                int byMeters = distanceA.CompareTo(distanceB);
                return byMeters != 0 ? byMeters : a.Id.CompareTo(b.Id);
            });

            // ...and take the first one.
            var nearest = byDistance[0];
            matches[i] = new Match(request.Id, nearest.Id,
                Geo.DistanceMeters(request.Lat, request.Lon, nearest.Lat, nearest.Lon));
        }
        return matches;
    }
}
