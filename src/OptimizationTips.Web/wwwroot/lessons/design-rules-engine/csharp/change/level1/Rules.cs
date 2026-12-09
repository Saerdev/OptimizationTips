using System.Reflection;

// The Composite and Interpreter patterns: a rule is a tree of small objects, and asking the
// root "does this record match?" walks the tree. Nothing here knows about Transaction:
// the same engine can screen orders, claims or sign-ups.
public interface IRule
{
    bool IsSatisfiedBy(object record);
}

public sealed class AllOf(IRule[] rules) : IRule
{
    public bool IsSatisfiedBy(object record)
    {
        foreach (var rule in rules)
            if (!rule.IsSatisfiedBy(record)) return false;
        return true;
    }
}

public sealed class AnyOf(IRule[] rules) : IRule
{
    public bool IsSatisfiedBy(object record)
    {
        foreach (var rule in rules)
            if (rule.IsSatisfiedBy(record)) return true;
        return false;
    }
}

public sealed class Not(IRule rule) : IRule
{
    public bool IsSatisfiedBy(object record) => !rule.IsSatisfiedBy(record);
}

// "Amount > 800": reads the named property from whatever record it's given and compares it
// with the configured value. Numbers, booleans and enums compare as numbers, text ordinally.
public sealed class Comparison(string field, string op, object value) : IRule
{
    public bool IsSatisfiedBy(object record)
    {
        PropertyInfo property = record.GetType().GetProperty(field)
            ?? throw new ArgumentException($"{record.GetType().Name} has no field '{field}'");
        object actual = property.GetValue(record);

        // New operators: "in" takes a list of values, "between" an inclusive { low, high }.
        if (op == "in")
            return ((object[])value).Any(v => Compare(actual, v) == 0);
        if (op == "between")
        {
            var range = (object[])value;
            return Compare(actual, range[0]) >= 0 && Compare(actual, range[1]) <= 0;
        }

        int order = Compare(actual, value);
        return op switch
        {
            "==" => order == 0,
            "!=" => order != 0,
            "<" => order < 0,
            "<=" => order <= 0,
            ">" => order > 0,
            ">=" => order >= 0,
            _ => throw new NotSupportedException($"Unknown operator '{op}'"),
        };
    }

    static int Compare(object actual, object expected)
    {
        if (actual is string text)
            return string.CompareOrdinal(text, (string)expected);

        // Enums are written by name in the rule JSON: turn "Electronics" into the enum value.
        if (actual is Enum && expected is string name)
            expected = Enum.Parse(actual.GetType(), name);

        return Convert.ToDouble(actual, CultureInfo.InvariantCulture)
            .CompareTo(Convert.ToDouble(expected, CultureInfo.InvariantCulture));
    }
}

public static class RuleFactory
{
    // Turns the JSON definition into the rule tree.
    public static IRule Build(Condition c) => c.Kind switch
    {
        "all" => new AllOf([.. c.Children.Select(Build)]),
        "any" => new AnyOf([.. c.Children.Select(Build)]),
        "not" => new Not(Build(c.Children[0])),
        "compare" => new Comparison(c.Field, c.Op, c.Value),
        _ => throw new NotSupportedException($"Unknown condition '{c.Kind}'"),
    };
}
