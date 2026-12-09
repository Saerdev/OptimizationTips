// The same value types, now telling .NET how to compare and hash them, through generic interfaces.

// The first digit of the HTTP status. One byte is plenty.
public enum StatusClass : byte { Informational = 1, Success = 2, Redirect = 3, ClientError = 4, ServerError = 5 }

// Which time series a call belongs to: one dashboard row. IEquatable<CallKey> gives the dictionary
// a strongly typed Equals (no boxing), and GetHashCode mixes all three fields properly, so keys
// spread over the buckets instead of piling into a few.
public readonly struct CallKey : IEquatable<CallKey>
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

    public bool Equals(CallKey other) =>
        Caller == other.Caller && Callee == other.Callee && StatusClass == other.StatusClass;

    public override bool Equals(object obj) => obj is CallKey other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Caller, Callee, StatusClass);
}

// A latency sample. IComparable<Latency> (generic) lets List.Sort compare two samples as structs,
// with no boxing; the non-generic IComparable took an object and boxed both sides of every compare.
public readonly struct Latency : IComparable<Latency>
{
    public Latency(int micros) => Micros = micros;

    public int Micros { get; }

    public int CompareTo(Latency other) => Micros.CompareTo(other.Micros);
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
