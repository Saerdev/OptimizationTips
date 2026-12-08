// The harness builds the test data and calls your Solution. It's identical for every level,
// so the timings compare like with like. Setup is not timed; Execute is.

// Positions are GPS coordinates in degrees: Lat (north-south), Lon (east-west).
public sealed record Driver(int Id, double Lat, double Lon);
public sealed record RideRequest(int Id, double Lat, double Lon);

// The nearest driver for one request, and how far away they are.
public readonly record struct Match(int RequestId, int DriverId, double DistanceMeters);

// One dispatch round: every available driver, and the requests waiting to be matched.
public sealed record DispatchRound(Driver[] Drivers, RideRequest[] Requests);

public static class Geo
{
    public const double EarthRadiusMeters = 6_371_000;
    public const double DegreesToRadians = Math.PI / 180;

    // Great-circle distance (haversine formula). Every level uses this exact function to measure
    // the final distance, so all levels agree to the last bit.
    public static double DistanceMeters(double lat1, double lon1, double lat2, double lon2)
    {
        double dLat = (lat2 - lat1) * DegreesToRadians;
        double dLon = (lon2 - lon1) * DegreesToRadians;
        double sinLat = Math.Sin(dLat / 2);
        double sinLon = Math.Sin(dLon / 2);
        double h = sinLat * sinLat +
                   Math.Cos(lat1 * DegreesToRadians) * Math.Cos(lat2 * DegreesToRadians) * sinLon * sinLon;
        return 2 * EarthRadiusMeters * Math.Asin(Math.Sqrt(Math.Min(1, h)));
    }
}

public static class Harness
{
    // Drivers online in the city at the same time.
    public const int DriverCount = 3000;

    // size = number of ride requests in the round. The city is about 30 × 30 km around
    // (52.37° N, 4.90° E). Drivers and riders gather around a few busy spots (station, airport,
    // nightlife), the rest are spread over the whole city.
    public static DispatchRound Setup(int size)
    {
        var random = new Random(42);
        (double Lat, double Lon)[] hotspots =
            [(52.379, 4.900), (52.309, 4.762), (52.364, 4.883), (52.338, 4.872), (52.398, 4.932)];

        (double Lat, double Lon) RandomPosition(double hotspotShare)
        {
            double lat, lon;
            if (random.NextDouble() < hotspotShare)
            {
                var spot = hotspots[random.Next(hotspots.Length)];
                // Roughly normal, within about 3 km of the spot.
                lat = spot.Lat + (random.NextDouble() + random.NextDouble() + random.NextDouble() - 1.5) * 0.018;
                lon = spot.Lon + (random.NextDouble() + random.NextDouble() + random.NextDouble() - 1.5) * 0.03;
            }
            else
            {
                lat = 52.37 + (random.NextDouble() - 0.5) * 0.27; // 30 km north-south
                lon = 4.90 + (random.NextDouble() - 0.5) * 0.44;  // 30 km east-west
            }
            // GPS fixes come with 6 decimals (about 10 cm).
            return (Math.Round(lat, 6), Math.Round(lon, 6));
        }

        var drivers = new Driver[DriverCount];
        for (int i = 0; i < drivers.Length; i++)
        {
            var (lat, lon) = RandomPosition(0.3);
            drivers[i] = new Driver(i + 1, lat, lon);
        }

        var requests = new RideRequest[size];
        for (int i = 0; i < requests.Length; i++)
        {
            var (lat, lon) = RandomPosition(0.5);
            requests[i] = new RideRequest(100_001 + i, lat, lon);
        }

        return new DispatchRound(drivers, requests);
    }

    public static Match[] Execute(DispatchRound round) =>
        Solution.FindNearest(round.Drivers, round.Requests);

    public static string Describe(Match[] matches)
    {
        long totalMeters = 0, checksum = 0;
        int farthest = 0;
        for (int i = 0; i < matches.Length; i++)
        {
            long meters = (long)Math.Round(matches[i].DistanceMeters, MidpointRounding.AwayFromZero);
            totalMeters += meters;
            if (matches[i].DistanceMeters > matches[farthest].DistanceMeters) farthest = i;
            checksum += (long)matches[i].DriverId * (i % 7 + 1) + meters;
        }
        var far = matches[farthest];
        return $"{matches.Length} requests, average pickup {totalMeters / matches.Length} m, " +
               $"farthest: request #{far.RequestId} -> driver #{far.DriverId} at {Math.Round(far.DistanceMeters, MidpointRounding.AwayFromZero)} m, " +
               $"checksum {checksum}";
    }
}
