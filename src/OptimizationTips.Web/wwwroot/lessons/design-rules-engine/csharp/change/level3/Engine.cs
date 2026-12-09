using System.Numerics;

// The batch, turned around: one array per field the rules read, instead of one object per
// transaction. Enums and booleans become numbers; text is dictionary-encoded (each distinct
// string gets a small number), so every column is a double[].
public sealed class Columns
{
    readonly Dictionary<string, double[]> numbers = [];
    readonly Dictionary<string, Dictionary<string, int>> textCodes = [];
    readonly Dictionary<(string Field, double Value), ulong[]> equalMasks = [];
    readonly Stack<ulong[]> spareMasks = new();

    public int Words { get; }

    Columns(int count) => Words = (count + 63) / 64;

    public static Columns Build(List<Transaction> records, HashSet<string> fields)
    {
        var columns = new Columns(records.Count);
        foreach (var field in fields)
        {
            switch (field)
            {
                case "Amount": columns.numbers[field] = Read(records, t => t.Amount); break;
                case "MerchantCategory": columns.numbers[field] = Read(records, t => (double)t.MerchantCategory); break;
                case "Channel": columns.numbers[field] = Read(records, t => (double)t.Channel); break;
                case "CustomerTier": columns.numbers[field] = Read(records, t => (double)t.CustomerTier); break;
                case "IsInternational": columns.numbers[field] = Read(records, t => t.IsInternational ? 1 : 0); break;
                case "Hour": columns.numbers[field] = Read(records, t => t.Hour); break;
                case "CardAgeDays": columns.numbers[field] = Read(records, t => t.CardAgeDays); break;
                case "AccountAgeDays": columns.numbers[field] = Read(records, t => t.AccountAgeDays); break;
                case "AttemptsLastHour": columns.numbers[field] = Read(records, t => t.AttemptsLastHour); break;
                case "Currency": columns.Encode(field, records, t => t.Currency); break;
                case "Country": columns.Encode(field, records, t => t.Country); break;
                default: throw new ArgumentException($"Transaction has no field '{field}'");
            }
        }
        return columns;
    }

    static double[] Read(List<Transaction> records, Func<Transaction, double> field)
    {
        var column = new double[records.Count];
        for (int i = 0; i < column.Length; i++) column[i] = field(records[i]);
        return column;
    }

    void Encode(string name, List<Transaction> records, Func<Transaction, string> field)
    {
        var codes = new Dictionary<string, int>();
        var column = new double[records.Count];
        for (int i = 0; i < column.Length; i++)
        {
            string value = field(records[i]);
            if (!codes.TryGetValue(value, out int code))
            {
                code = codes.Count;
                codes.Add(value, code);
            }
            column[i] = code;
        }
        numbers[name] = column;
        textCodes[name] = codes;
    }

    public double[] Number(string field) => textCodes.ContainsKey(field)
        ? throw new NotSupportedException($"Only == and != are supported on text field '{field}'")
        : numbers[field];

    static readonly Dictionary<string, Type> Enums = new()
    {
        ["MerchantCategory"] = typeof(MerchantCategory),
        ["Channel"] = typeof(Channel),
        ["CustomerTier"] = typeof(CustomerTier),
    };

    // The configured value in the column's terms: "Electronics" -> 4, "KP" -> its code
    // (or -1 if no transaction in this batch has it, which then matches nothing).
    public double ToNumber(string field, object value)
    {
        if (textCodes.TryGetValue(field, out var codes))
            return codes.TryGetValue((string)value, out int code) ? code : -1;
        return value is string name && Enums.TryGetValue(field, out var type)
            ? Convert.ToDouble(Enum.Parse(type, name), CultureInfo.InvariantCulture)
            : Convert.ToDouble(value, CultureInfo.InvariantCulture);
    }

    public ulong[] EqualMask(string field, double value)
    {
        if (!equalMasks.TryGetValue((field, value), out var mask))
        {
            mask = new ulong[Words];
            Kernels.Fill(numbers[field], value, mask, default(Equal));
            equalMasks.Add((field, value), mask);
        }
        return mask;
    }

    // Temporary masks for And/Or, reused instead of allocated per node.
    public ulong[] RentMask() => spareMasks.Count > 0 ? spareMasks.Pop() : new ulong[Words];
    public void ReturnMask(ulong[] mask) => spareMasks.Push(mask);
}

public static class RuleEngine
{
    public static int[] Screen(List<Transaction> records, RuleDefinition[] definitions)
    {
        IRule[] rules = [.. definitions.Select(d => RuleFactory.Build(d.When))];
        var fields = new HashSet<string>();
        foreach (var rule in rules) rule.CollectFields(fields);
        var columns = Columns.Build(records, fields);

        int n = records.Count, words = columns.Words;
        var matched = new int[n];
        Array.Fill(matched, -1);

        // remaining: records no earlier rule has claimed. A rule only takes records still in it.
        var remaining = new ulong[words];
        Array.Fill(remaining, ulong.MaxValue);
        if (n % 64 != 0) remaining[^1] = (1UL << (n % 64)) - 1;

        var mask = new ulong[words];
        for (int r = 0; r < rules.Length; r++)
        {
            rules[r].Evaluate(columns, mask);
            for (int w = 0; w < words; w++)
            {
                ulong hits = mask[w] & remaining[w];
                remaining[w] &= ~hits;
                while (hits != 0)
                {
                    matched[w * 64 + BitOperations.TrailingZeroCount(hits)] = r;
                    hits &= hits - 1;
                }
            }
        }
        return matched;
    }
}
