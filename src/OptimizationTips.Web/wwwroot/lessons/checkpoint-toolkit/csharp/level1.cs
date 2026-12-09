using System.Globalization;
using System.Text;

public static class Solution
{
    public sealed class Trip
    {
        public string Id { get; init; }
        public int RequestedAt { get; init; }     // seconds since midnight
        public int Pickup { get; init; }          // index into the zone list
        public int Dropoff { get; init; }
        public string DriverId { get; init; }
        public int FareCents { get; init; }
        public bool Completed { get; init; }
    }

    public sealed class DemandPoint
    {
        public int Zone { get; init; }
        public int Minute { get; init; }          // minute of the day
        public int Demand { get; init; }          // requests in the 30 minutes up to and including Minute
        public double Ratio { get; init; }        // Demand divided by the zone's average 30-minute demand
    }

    const int MinutesPerDay = 24 * 60;
    const int Window = 30;                        // minutes of demand the surge price looks at
    const int PoolingSeconds = 120;

    public static SurgeReport BuildReport(SurgeInput input)
    {
        var zones = input.Zones;

        // 1. Parse the export.
        var trips = new List<Trip>(input.TripLines.Length);
        foreach (var line in input.TripLines)
        {
            var fields = line.Split(',');
            var requestedAt = TimeSpan.ParseExact(fields[1], @"hh\:mm\:ss", CultureInfo.InvariantCulture);
            trips.Add(new Trip
            {
                Id = fields[0],
                RequestedAt = (int)requestedAt.TotalSeconds,
                Pickup = zones.FindIndex(z => z.Code == fields[2]),
                Dropoff = zones.FindIndex(z => z.Code == fields[3]),
                DriverId = fields[4],
                FareCents = int.Parse(fields[5], CultureInfo.InvariantCulture),
                Completed = fields[6] == "completed",
            });
        }

        // 2. Requests per zone per minute.
        var requestsPerMinute = new Dictionary<string, int>();
        foreach (var trip in trips)
        {
            string key = $"{trip.Pickup}|{trip.RequestedAt / 60}";
            requestsPerMinute[key] = requestsPerMinute.GetValueOrDefault(key) + 1;
        }

        // 3. Rolling 30-minute demand for every zone and minute, compared with the zone's average.
        var points = new List<DemandPoint>();
        var zoneRequests = new int[zones.Count];
        var peakDemand = new int[zones.Count];
        var peakMinute = new int[zones.Count];
        var surgeMinutes = new int[zones.Count];
        for (int z = 0; z < zones.Count; z++)
        {
            for (int minute = 0; minute < MinutesPerDay; minute++)
                zoneRequests[z] += requestsPerMinute.GetValueOrDefault($"{z}|{minute}");
            double average = zoneRequests[z] * Window / (double)MinutesPerDay;

            for (int minute = 0; minute < MinutesPerDay; minute++)
            {
                int demand = 0;
                for (int m = Math.Max(0, minute - Window + 1); m <= minute; m++)
                    demand += requestsPerMinute.GetValueOrDefault($"{z}|{m}");

                var point = new DemandPoint { Zone = z, Minute = minute, Demand = demand, Ratio = average > 0 ? demand / average : 0 };
                points.Add(point);
                if (demand > peakDemand[z])
                {
                    peakDemand[z] = demand;
                    peakMinute[z] = minute;
                }
                if (IsSurge(point))
                    surgeMinutes[z]++;
            }
        }

        // 4. The 20 moments with the highest surge ratio.
        var topMoments = points
            .OrderByDescending(p => p.Ratio)
            .ThenBy(p => p.Zone)
            .ThenBy(p => p.Minute)
            .Take(20)
            .ToList();

        // 5. Pooling: pairs of completed trips with the same pickup and drop-off zone, requested within
        //    two minutes of each other, that could have shared one car.
        var poolablePairs = new int[zones.Count];
        for (int z = 0; z < zones.Count; z++)
        {
            var fromZone = trips.Where(t => t.Completed && t.Pickup == z).ToList();
            for (int i = 0; i < fromZone.Count; i++)
            {
                for (int j = i + 1; j < fromZone.Count; j++)
                {
                    if (fromZone[i].Dropoff == fromZone[j].Dropoff &&
                        Math.Abs(fromZone[i].RequestedAt - fromZone[j].RequestedAt) <= PoolingSeconds)
                        poolablePairs[z]++;
                }
            }
        }

        // 6. The report.
        int completed = trips.Count(t => t.Completed);
        long grossCents = trips.Sum(t => (long)t.FareCents);
        var text = new StringBuilder();
        text.AppendLine("SURGE REVIEW");
        text.AppendLine($"Requests: {trips.Count}  completed {completed}  cancelled {trips.Count - completed}  gross fares {grossCents / 100}.{grossCents % 100:D2}");
        text.AppendLine();
        text.AppendLine("ZONES");
        for (int z = 0; z < zones.Count; z++)
        {
            text.AppendLine($"{zones[z].Code,-4} {zones[z].Name,-24} {zoneRequests[z],6} requests  " +
                            $"peak {peakDemand[z],4} at {Clock(peakMinute[z])}  surge {surgeMinutes[z],4} min  pool {poolablePairs[z],5}");
        }
        text.AppendLine();
        text.AppendLine("TOP 20 SURGE MOMENTS (30-minute demand vs. the zone's average)");
        for (int i = 0; i < topMoments.Count; i++)
        {
            var p = topMoments[i];
            text.AppendLine($"{i + 1,2}. {zones[p.Zone].Code,-4} {zones[p.Zone].Name,-24} {Clock(p.Minute)}  demand {p.Demand,4}  x{p.Ratio.ToString("F2", CultureInfo.InvariantCulture)}");
        }
        text.AppendLine();
        int totalPairs = poolablePairs.Sum();
        text.AppendLine($"POOLING: {totalPairs} pairs of completed trips could have shared a car");

        return new SurgeReport(text.ToString(), trips.Count, surgeMinutes.Sum(), totalPairs);
    }

    // A zone is surging when demand is at least twice its average and there's real volume.
    static bool IsSurge(DemandPoint point) => point.Ratio >= 2 && point.Demand >= 20;

    static string Clock(int minute) => $"{minute / 60:D2}:{minute % 60:D2}";
}
