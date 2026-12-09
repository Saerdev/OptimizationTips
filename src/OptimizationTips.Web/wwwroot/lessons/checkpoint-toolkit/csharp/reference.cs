using System.Globalization;
using System.Text;

public static class Solution
{
    const int MinutesPerDay = 24 * 60;
    const int Window = 30;
    const int PoolingSeconds = 120;
    const int TopCount = 20;

    readonly record struct Moment(double Ratio, int Zone, int Minute, int Demand)
    {
        // Highest ratio first, then lower zone, then earlier minute: the starting code's OrderBy.
        public bool RanksAbove(Moment other) =>
            Ratio > other.Ratio || (Ratio == other.Ratio && (Zone < other.Zone || (Zone == other.Zone && Minute < other.Minute)));
    }

    public static SurgeReport BuildReport(SurgeInput input)
    {
        var zones = input.Zones;
        int zoneCount = zones.Count;
        var lines = input.TripLines;

        // Zone code -> index, built once. Codes are short ("Z07"), so each one packs into a ulong:
        // the lookup hashes one number instead of a string, and the parser never allocates a substring.
        var zoneIndex = new Dictionary<ulong, int>(zoneCount);
        for (int z = 0; z < zoneCount; z++)
            zoneIndex.Add(PackCode(zones[z].Code), z);

        // 1 + 2. Parse each line with spans and count it straight into a flat [zone, minute] table.
        //        Completed trips also go into two columns, route and time, for pooling.
        var requestsPerMinute = new int[zoneCount * MinutesPerDay];
        var tripRoute = new int[lines.Length];
        var tripSecond = new int[lines.Length];
        int poolCount = 0, completed = 0;
        long grossCents = 0;
        foreach (string line in lines)
        {
            ReadOnlySpan<char> rest = line.AsSpan(line.IndexOf(',') + 1);        // skip the trip id
            int seconds = ((rest[0] - '0') * 10 + (rest[1] - '0')) * 3600
                        + ((rest[3] - '0') * 10 + (rest[4] - '0')) * 60
                        + (rest[6] - '0') * 10 + (rest[7] - '0');
            rest = rest[9..];
            int comma = rest.IndexOf(',');
            int pickup = zoneIndex[PackCode(rest[..comma])];
            rest = rest[(comma + 1)..];
            comma = rest.IndexOf(',');
            int dropoff = zoneIndex[PackCode(rest[..comma])];
            rest = rest[(comma + 1)..];
            rest = rest[(rest.IndexOf(',') + 1)..];                                // skip the driver
            int fare = 0, p = 0;
            while (rest[p] != ',')
                fare = fare * 10 + (rest[p++] - '0');
            bool isCompleted = rest[(p + 1)..].SequenceEqual("completed");

            requestsPerMinute[pickup * MinutesPerDay + seconds / 60]++;
            grossCents += fare;
            if (isCompleted)
            {
                completed++;
                tripRoute[poolCount] = pickup * zoneCount + dropoff;
                tripSecond[poolCount] = seconds;
                poolCount++;
            }
        }

        // 3 + 4. One pass per zone with a running 30-minute sum, keeping only the best 20 moments.
        var zoneRequests = new int[zoneCount];
        var peakDemand = new int[zoneCount];
        var peakMinute = new int[zoneCount];
        var surgeMinutes = new int[zoneCount];
        var top = new Moment[TopCount];
        int topLength = 0;
        for (int z = 0; z < zoneCount; z++)
        {
            var row = requestsPerMinute.AsSpan(z * MinutesPerDay, MinutesPerDay);
            int requests = 0;
            foreach (int count in row)
                requests += count;
            zoneRequests[z] = requests;
            double average = requests * Window / (double)MinutesPerDay;

            int demand = 0;
            for (int minute = 0; minute < MinutesPerDay; minute++)
            {
                demand += row[minute];
                if (minute >= Window)
                    demand -= row[minute - Window];

                double ratio = average > 0 ? demand / average : 0;
                if (demand > peakDemand[z])
                {
                    peakDemand[z] = demand;
                    peakMinute[z] = minute;
                }
                if (ratio >= 2 && demand >= 20)
                    surgeMinutes[z]++;

                var moment = new Moment(ratio, z, minute, demand);
                if (topLength == TopCount && !moment.RanksAbove(top[TopCount - 1]))
                    continue;
                int i = Math.Min(topLength, TopCount - 1);
                while (i > 0 && moment.RanksAbove(top[i - 1]))
                {
                    top[i] = top[i - 1];
                    i--;
                }
                top[i] = moment;
                topLength = Math.Min(topLength + 1, TopCount);
            }
        }

        // 5. Pooling. Group the completed trips by route (pickup, drop-off) with a counting sort, sort
        //    each route's few times, then sweep: each trip pairs with the trips after it on the same
        //    route up to two minutes later, and `end` only moves forward.
        int routeCount = zoneCount * zoneCount;
        var routeStart = new int[routeCount + 1];
        for (int t = 0; t < poolCount; t++)
            routeStart[tripRoute[t] + 1]++;
        for (int r = 0; r < routeCount; r++)
            routeStart[r + 1] += routeStart[r];
        var times = new int[poolCount];
        var next = routeStart[..routeCount];
        for (int t = 0; t < poolCount; t++)
            times[next[tripRoute[t]]++] = tripSecond[t];

        var poolablePairs = new int[zoneCount];
        for (int r = 0; r < routeCount; r++)
        {
            var route = times.AsSpan(routeStart[r], routeStart[r + 1] - routeStart[r]);
            if (route.Length < 2)
                continue;
            route.Sort();
            int pairs = 0, end = 1;
            for (int i = 0; i < route.Length; i++)
            {
                if (end <= i)
                    end = i + 1;
                while (end < route.Length && route[end] - route[i] <= PoolingSeconds)
                    end++;
                pairs += end - i - 1;
            }
            poolablePairs[r / zoneCount] += pairs;
        }

        // 6. The report, exactly as before.
        int totalRequests = lines.Length;
        var text = new StringBuilder(16 * 1024);
        text.AppendLine("SURGE REVIEW");
        text.AppendLine($"Requests: {totalRequests}  completed {completed}  cancelled {totalRequests - completed}  gross fares {grossCents / 100}.{grossCents % 100:D2}");
        text.AppendLine();
        text.AppendLine("ZONES");
        for (int z = 0; z < zoneCount; z++)
        {
            text.AppendLine($"{zones[z].Code,-4} {zones[z].Name,-24} {zoneRequests[z],6} requests  " +
                            $"peak {peakDemand[z],4} at {Clock(peakMinute[z])}  surge {surgeMinutes[z],4} min  pool {poolablePairs[z],5}");
        }
        text.AppendLine();
        text.AppendLine("TOP 20 SURGE MOMENTS (30-minute demand vs. the zone's average)");
        for (int i = 0; i < topLength; i++)
        {
            var p = top[i];
            text.AppendLine($"{i + 1,2}. {zones[p.Zone].Code,-4} {zones[p.Zone].Name,-24} {Clock(p.Minute)}  demand {p.Demand,4}  x{p.Ratio.ToString("F2", CultureInfo.InvariantCulture)}");
        }
        text.AppendLine();
        int totalPairs = poolablePairs.Sum();
        text.AppendLine($"POOLING: {totalPairs} pairs of completed trips could have shared a car");

        return new SurgeReport(text.ToString(), totalRequests, surgeMinutes.Sum(), totalPairs);
    }

    // Up to four 16-bit chars in one ulong. Zone codes are checked to fit when the index is built.
    static ulong PackCode(ReadOnlySpan<char> code)
    {
        if (code.Length > 4)
            throw new FormatException($"Zone code '{code}' is longer than 4 characters");
        ulong key = 0;
        foreach (char c in code)
            key = (key << 16) | c;
        return key;
    }

    static string Clock(int minute) => $"{minute / 60:D2}:{minute % 60:D2}";
}
