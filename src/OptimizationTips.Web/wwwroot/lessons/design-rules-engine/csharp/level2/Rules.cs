// Same tree, but it's no longer what runs per record. Each node compiles itself, once, into a
// delegate: the field name is resolved to a typed accessor, the configured value is converted
// to a double or a string, and the operator is chosen. Evaluating a record then calls the
// delegates: no reflection, no boxing, no parsing, no string switch.
public interface IRule
{
    Func<Transaction, bool> Compile();
}

public sealed class AllOf(IRule[] rules) : IRule
{
    public Func<Transaction, bool> Compile()
    {
        Func<Transaction, bool>[] parts = [.. rules.Select(r => r.Compile())];
        if (parts.Length == 2)
        {
            var (a, b) = (parts[0], parts[1]);
            return t => a(t) && b(t);
        }
        return t =>
        {
            foreach (var part in parts)
                if (!part(t)) return false;
            return true;
        };
    }
}

public sealed class AnyOf(IRule[] rules) : IRule
{
    public Func<Transaction, bool> Compile()
    {
        Func<Transaction, bool>[] parts = [.. rules.Select(r => r.Compile())];
        if (parts.Length == 2)
        {
            var (a, b) = (parts[0], parts[1]);
            return t => a(t) || b(t);
        }
        return t =>
        {
            foreach (var part in parts)
                if (part(t)) return true;
            return false;
        };
    }
}

public sealed class Not(IRule rule) : IRule
{
    public Func<Transaction, bool> Compile()
    {
        var inner = rule.Compile();
        return t => !inner(t);
    }
}

public sealed class Comparison(string field, string op, object value) : IRule
{
    public Func<Transaction, bool> Compile()
    {
        if (TransactionFields.Numbers.TryGetValue(field, out var number))
        {
            double c = TransactionFields.ToNumber(field, value);
            return op switch
            {
                "==" => t => number(t) == c,
                "!=" => t => number(t) != c,
                "<" => t => number(t) < c,
                "<=" => t => number(t) <= c,
                ">" => t => number(t) > c,
                ">=" => t => number(t) >= c,
                _ => throw new NotSupportedException($"Unknown operator '{op}'"),
            };
        }
        if (TransactionFields.Texts.TryGetValue(field, out var text))
        {
            string c = (string)value;
            return op switch
            {
                "==" => t => string.Equals(text(t), c),
                "!=" => t => !string.Equals(text(t), c),
                "<" => t => string.CompareOrdinal(text(t), c) < 0,
                "<=" => t => string.CompareOrdinal(text(t), c) <= 0,
                ">" => t => string.CompareOrdinal(text(t), c) > 0,
                ">=" => t => string.CompareOrdinal(text(t), c) >= 0,
                _ => throw new NotSupportedException($"Unknown operator '{op}'"),
            };
        }
        throw new ArgumentException($"Transaction has no field '{field}'");
    }
}

// The one place that knows Transaction's fields: written once by hand (or generated),
// instead of being discovered by reflection on every comparison.
public static class TransactionFields
{
    public static readonly Dictionary<string, Func<Transaction, double>> Numbers = new()
    {
        ["Amount"] = t => t.Amount,
        ["MerchantCategory"] = t => (double)t.MerchantCategory,
        ["Channel"] = t => (double)t.Channel,
        ["CustomerTier"] = t => (double)t.CustomerTier,
        ["IsInternational"] = t => t.IsInternational ? 1 : 0,
        ["Hour"] = t => t.Hour,
        ["CardAgeDays"] = t => t.CardAgeDays,
        ["AccountAgeDays"] = t => t.AccountAgeDays,
        ["AttemptsLastHour"] = t => t.AttemptsLastHour,
    };

    public static readonly Dictionary<string, Func<Transaction, string>> Texts = new()
    {
        ["Currency"] = t => t.Currency,
        ["Country"] = t => t.Country,
    };

    static readonly Dictionary<string, Type> Enums = new()
    {
        ["MerchantCategory"] = typeof(MerchantCategory),
        ["Channel"] = typeof(Channel),
        ["CustomerTier"] = typeof(CustomerTier),
    };

    // The configured value as a number, parsed once: "Electronics" becomes 4.0, true becomes 1.0.
    public static double ToNumber(string field, object value) =>
        value is string name && Enums.TryGetValue(field, out var type)
            ? Convert.ToDouble(Enum.Parse(type, name), CultureInfo.InvariantCulture)
            : Convert.ToDouble(value, CultureInfo.InvariantCulture);
}

public static class RuleFactory
{
    public static IRule Build(Condition c) => c.Kind switch
    {
        "all" => new AllOf([.. c.Children.Select(Build)]),
        "any" => new AnyOf([.. c.Children.Select(Build)]),
        "not" => new Not(Build(c.Children[0])),
        "compare" => new Comparison(c.Field, c.Op, c.Value),
        _ => throw new NotSupportedException($"Unknown condition '{c.Kind}'"),
    };
}
