// The harness builds one day of ride requests and calls your Solution. It's identical for the starting
// code and the reference, so the timings compare like with like. Setup is not timed; Execute is.

// A pickup/drop-off zone of the city.
public sealed record Zone(string Code, string Name);   // "Z07", "Harbourfront"

// One day of ride requests as the dispatch system exports them, one CSV line per request:
//   tripId,requestedAt,pickupZone,dropoffZone,driverId,fareCents,status
//   TR-0004211,08:14:05,Z07,Z31,D-1042,1890,completed
// requestedAt is the time of day (HH:mm:ss). status is "completed" or "cancelled" (cancelled fares are 0).
public sealed record SurgeInput(string[] TripLines, List<Zone> Zones);

// The surge review the pricing team reads every morning, plus the numbers for the summary line.
public sealed record SurgeReport(string Text, int Requests, int SurgeMinutes, int PoolablePairs);

public static class Harness
{
    static readonly string[] Places = ["Harbourfront", "Old Town", "Central Station", "Airport", "University",
        "Riverside", "Market Square", "Tech Park", "Stadium", "Hospital", "Museum Quarter", "Docklands",
        "North Hills", "Lakeside", "Arena", "Fairgrounds", "Chinatown", "Financial District", "West End", "Uptown"];
    static readonly string[] Suffixes = ["", " North", " South", " East", " West"];

    // size = ride requests in the day. 40 zones, 2,500 drivers. Requests peak in the morning and
    // evening rush, and a few events (a concert, a match) flood one zone for an hour.
    public static SurgeInput Setup(int size)
    {
        var random = new Random(42);
        const int ZoneCount = 40;
        var zones = new List<Zone>(ZoneCount);
        for (int z = 0; z < ZoneCount; z++)
            zones.Add(new Zone($"Z{z + 1:D2}", Places[z % Places.Length] + Suffixes[z / Places.Length]));

        // Some zones are busier than others, and a few are where everyone goes (airport, station).
        var pickupWeight = new double[ZoneCount];
        for (int z = 0; z < ZoneCount; z++)
            pickupWeight[z] = 1 + 3 * random.NextDouble();
        int[] hubs = [2, 3, 22, 23];

        // (zone, minute of the day) of each event.
        (int Zone, int Minute)[] events = [(8, 19 * 60 + 30), (14, 21 * 60 + 45), (35, 13 * 60), (18, 16 * 60 + 10), (8, 22 * 60 + 50), (31, 11 * 60 + 20)];

        var lines = new string[size];
        for (int i = 0; i < size; i++)
        {
            int pickup, minute;
            double kind = random.NextDouble();
            if (kind < 0.12)
            {
                var e = events[random.Next(events.Length)];
                pickup = e.Zone;
                minute = e.Minute + (int)(Normal(random) * 15);
            }
            else
            {
                pickup = Pick(random, pickupWeight);
                minute = kind < 0.40 ? 6 * 60 + random.Next(18 * 60)          // all day
                       : kind < 0.70 ? 8 * 60 + 15 + (int)(Normal(random) * 40) // morning rush
                       : 18 * 60 + (int)(Normal(random) * 60);                  // evening rush
            }
            minute = Math.Clamp(minute, 0, 24 * 60 - 1);
            int second = minute * 60 + random.Next(60);
            int dropoff = random.Next(10) < 3 ? hubs[random.Next(hubs.Length)] : random.Next(ZoneCount);
            bool completed = random.Next(100) < 86;
            int fare = completed ? 600 + random.Next(4000) : 0;
            lines[i] = $"TR-{i + 1:D7},{second / 3600:D2}:{second / 60 % 60:D2}:{second % 60:D2},{zones[pickup].Code},{zones[dropoff].Code},D-{1000 + random.Next(2500)},{fare},{(completed ? "completed" : "cancelled")}";
        }
        // The export is ordered by trip id, which isn't quite time order.
        return new SurgeInput(lines, zones);
    }

    static double Normal(Random random) =>
        Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble());

    static int Pick(Random random, double[] weights)
    {
        double total = 0;
        foreach (double w in weights)
            total += w;
        double r = random.NextDouble() * total;
        for (int i = 0; i < weights.Length; i++)
        {
            r -= weights[i];
            if (r < 0)
                return i;
        }
        return weights.Length - 1;
    }

    public static SurgeReport Execute(SurgeInput input) => Solution.BuildReport(input);

    public static string Describe(SurgeReport report)
    {
        ulong hash = 14695981039346656037;
        foreach (char c in report.Text)
            hash = (hash ^ c) * 1099511628211;
        return $"{report.Requests} requests, {report.SurgeMinutes} surge minutes, {report.PoolablePairs} poolable pairs, " +
               $"report {report.Text.Length} chars, hash {hash:x16}";
    }
}
