using System.Globalization;

namespace OptimizationTips.Web.Services;

public static class Format
{
    static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    public static string Duration(double ms) => ms switch
    {
        < 0.001 => $"{(ms * 1_000_000).ToString("0", Invariant)} ns",
        < 1 => $"{(ms * 1000).ToString(ms < 0.01 ? "0.0" : "0", Invariant)} µs",
        < 10 => $"{ms.ToString("0.00", Invariant)} ms",
        < 1000 => $"{ms.ToString("0.0", Invariant)} ms",
        _ => $"{(ms / 1000).ToString("0.00", Invariant)} s",
    };

    public static string Speedup(double factor) => factor switch
    {
        < 10 => $"{factor.ToString("0.0", Invariant)}×",
        _ => $"{factor.ToString("#,0", Invariant)}×",
    };

    public static string Number(long value) => value.ToString("#,0", Invariant);
}
