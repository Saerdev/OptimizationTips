// The harness builds a minute of service-to-service call logs from the service mesh and times
// Metrics.Summarize: the aggregation the dashboard runs every minute. It's identical for every level.

// One call as the mesh sidecar logs it: which service called which, the HTTP status, the latency.
public readonly record struct CallLog(int Caller, int Callee, int StatusCode, int LatencyMicros);

// One row of the dashboard: a caller, a callee and a status class (2 = 2xx, 4 = 4xx, ...).
public sealed record SummaryRow(int Caller, int Callee, int StatusClass, int Calls, long MeanMicros, int P95Micros, int MaxMicros);

public static class Harness
{
    // Services are numbered 0..Services-1 by the service registry. The first 16 are front ends
    // (web, mobile and partner gateways): they make most of the calls, to a few backends each.
    // The rest are backends that fan out to more dependencies, less often.
    public const int Services = 64;
    const int FrontEnds = 16;

    // size = calls in the minute.
    public static CallLog[] Setup(int size)
    {
        var random = new Random(42);
        var callees = new int[Services][];
        for (int s = 0; s < Services; s++)
        {
            var picked = new List<int>();
            int want = s < FrontEnds ? 4 : 16;
            while (picked.Count < want)
            {
                int c = FrontEnds + random.Next(Services - FrontEnds);
                if (c != s && !picked.Contains(c)) picked.Add(c);
            }
            callees[s] = picked.ToArray();
        }

        int[] statuses = [200, 200, 200, 200, 200, 200, 201, 204, 304, 400, 401, 404, 409, 429, 500, 502, 503];
        var logs = new CallLog[size];
        for (int i = 0; i < size; i++)
        {
            int caller = random.Next(5) == 0 ? FrontEnds + random.Next(Services - FrontEnds) : random.Next(FrontEnds);
            var targets = callees[caller];
            int callee = targets[random.Next(targets.Length)];
            int status = statuses[random.Next(statuses.Length)];
            int latency = 800 + random.Next(20_000) + (random.Next(50) == 0 ? random.Next(500_000) : 0);
            logs[i] = new CallLog(caller, callee, status, latency);
        }
        return logs;
    }

    public static List<SummaryRow> Execute(CallLog[] logs) => Metrics.Summarize(logs);

    public static string Describe(List<SummaryRow> rows)
    {
        var sorted = rows.OrderBy(r => r.Caller).ThenBy(r => r.Callee).ThenBy(r => r.StatusClass).ToList();
        long calls = 0, p95 = 0, checksum = 0;
        for (int i = 0; i < sorted.Count; i++)
        {
            var r = sorted[i];
            calls += r.Calls;
            p95 += r.P95Micros;
            checksum += (r.MeanMicros + 3L * r.P95Micros + 7L * r.MaxMicros + r.Calls) * (i % 31 + 1);
        }
        return $"{sorted.Count} rows, {calls} calls, sum of p95 {p95} us, checksum {checksum}";
    }
}
