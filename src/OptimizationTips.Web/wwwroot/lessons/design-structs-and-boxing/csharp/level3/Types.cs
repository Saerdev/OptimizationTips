// The value types from level 2. The key is three small ids, so it can also be an array index.

// The first digit of the HTTP status. One byte is plenty.
public enum StatusClass : byte { Informational = 1, Success = 2, Redirect = 3, ClientError = 4, ServerError = 5 }

// Which time series a call belongs to: one dashboard row. It keeps its equality and hashing from
// level 2 (anything else that uses it as a key still works), and gains a slot number.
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

    // Status classes run 1..5; six slots per caller/callee pair keeps the arithmetic simple.
    public const int StatusClasses = 6;
    public const int SlotCount = Harness.Services * Harness.Services * StatusClasses;

    // The key's position in a dense table: every possible key has its own slot, so finding a
    // series is a multiply and an add instead of a hash, a bucket walk and an Equals.
    public int Slot => (Caller * Harness.Services + Callee) * StatusClasses + (int)StatusClass;

    public static CallKey FromSlot(int slot) =>
        new(slot / (Harness.Services * StatusClasses), slot / StatusClasses % Harness.Services, (StatusClass)(slot % StatusClasses));
}

// A latency sample, unchanged from level 2.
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
