// Small value types for the metrics pipeline. They're structs because they're tiny and created
// by the million: no heap object per call, no garbage. Or so the thinking goes.

// The first digit of the HTTP status. One byte is plenty.
public enum StatusClass : byte { Informational = 1, Success = 2, Redirect = 3, ClientError = 4, ServerError = 5 }

// Which time series a call belongs to: one dashboard row. Two ids and a status class.
public struct CallKey
{
    public CallKey(int caller, int callee, StatusClass statusClass)
    {
        Caller = caller;
        Callee = callee;
        StatusClass = statusClass;
    }

    public int Caller { get; }
    public int Callee { get; }
    public StatusClass StatusClass { get; }
}

// A latency sample. Sortable, so the aggregator can find percentiles.
public readonly struct Latency : IComparable
{
    public Latency(int micros) => Micros = micros;

    public int Micros { get; }

    public int CompareTo(object obj) => Micros.CompareTo(((Latency)obj).Micros);
}

// Anything the aggregator can record. Calls today; queue waits and DB queries are planned.
public interface IMeasurement
{
    CallKey Key { get; }
    Latency Latency { get; }
}

public readonly struct CallMeasurement : IMeasurement
{
    public CallMeasurement(CallLog log)
    {
        Key = new CallKey(log.Caller, log.Callee, (StatusClass)(log.StatusCode / 100));
        Latency = new Latency(log.LatencyMicros);
    }

    public CallKey Key { get; }
    public Latency Latency { get; }
}
