// Same tree again, but a node no longer answers "does this record match?". It answers
// "which records in the batch match?" as a bitmask: one bit per transaction, 64 per ulong.
// The tree is walked once per batch instead of once per record, and the leaves are tight
// loops over a column of numbers.
public interface IRule
{
    void Evaluate(Columns columns, ulong[] result);
    void CollectFields(HashSet<string> fields);
}

public sealed class AllOf(IRule[] rules) : IRule
{
    public void Evaluate(Columns columns, ulong[] result)
    {
        rules[0].Evaluate(columns, result);
        var scratch = columns.RentMask();
        for (int k = 1; k < rules.Length; k++)
        {
            rules[k].Evaluate(columns, scratch);
            for (int w = 0; w < result.Length; w++) result[w] &= scratch[w];
        }
        columns.ReturnMask(scratch);
    }

    public void CollectFields(HashSet<string> fields)
    {
        foreach (var rule in rules) rule.CollectFields(fields);
    }
}

public sealed class AnyOf(IRule[] rules) : IRule
{
    public void Evaluate(Columns columns, ulong[] result)
    {
        rules[0].Evaluate(columns, result);
        var scratch = columns.RentMask();
        for (int k = 1; k < rules.Length; k++)
        {
            rules[k].Evaluate(columns, scratch);
            for (int w = 0; w < result.Length; w++) result[w] |= scratch[w];
        }
        columns.ReturnMask(scratch);
    }

    public void CollectFields(HashSet<string> fields)
    {
        foreach (var rule in rules) rule.CollectFields(fields);
    }
}

public sealed class Not(IRule rule) : IRule
{
    // Bits past the last record may come out set; the engine never reads them.
    public void Evaluate(Columns columns, ulong[] result)
    {
        rule.Evaluate(columns, result);
        for (int w = 0; w < result.Length; w++) result[w] = ~result[w];
    }

    public void CollectFields(HashSet<string> fields) => rule.CollectFields(fields);
}

public sealed class Comparison(string field, string op, object value) : IRule
{
    public void CollectFields(HashSet<string> fields) => fields.Add(field);

    public void Evaluate(Columns columns, ulong[] result)
    {
        if (op == "in")
        {
            // A list of values is the union of their equality masks (each one cached by Columns).
            Array.Clear(result);
            foreach (var item in (object[])value)
            {
                var equal = columns.EqualMask(field, columns.ToNumber(field, item));
                for (int w = 0; w < result.Length; w++) result[w] |= equal[w];
            }
            return;
        }
        if (op == "between")
        {
            var range = (object[])value;
            Kernels.FillBetween(columns.Number(field), columns.ToNumber(field, range[0]), columns.ToNumber(field, range[1]), result);
            return;
        }

        double c = columns.ToNumber(field, value);
        if (op is "==" or "!=")
        {
            // Equality on a field with few values ("MerchantCategory == Crypto") is asked by many
            // rules: Columns computes each (field, value) mask once per batch and we copy it.
            var equal = columns.EqualMask(field, c);
            if (op == "==") Array.Copy(equal, result, result.Length);
            else for (int w = 0; w < result.Length; w++) result[w] = ~equal[w];
            return;
        }

        var column = columns.Number(field);
        switch (op)
        {
            case "<": Kernels.Fill(column, c, result, default(Less)); break;
            case "<=": Kernels.Fill(column, c, result, default(LessOrEqual)); break;
            case ">": Kernels.Fill(column, c, result, default(Greater)); break;
            case ">=": Kernels.Fill(column, c, result, default(GreaterOrEqual)); break;
            default: throw new NotSupportedException($"Unknown operator '{op}'");
        }
    }
}

// Each operator is a struct, so the JIT compiles a separate, fully inlined loop per operator.
public interface ITest { bool Test(double x, double c); }
public struct Equal : ITest { public readonly bool Test(double x, double c) => x == c; }
public struct Less : ITest { public readonly bool Test(double x, double c) => x < c; }
public struct LessOrEqual : ITest { public readonly bool Test(double x, double c) => x <= c; }
public struct Greater : ITest { public readonly bool Test(double x, double c) => x > c; }
public struct GreaterOrEqual : ITest { public readonly bool Test(double x, double c) => x >= c; }

public static class Kernels
{
    // One bit per record: bit j of result[w] is the test for record w * 64 + j.
    public static void Fill<TTest>(double[] column, double c, ulong[] result, TTest test) where TTest : struct, ITest
    {
        int i = 0;
        for (int w = 0; w < result.Length; w++)
        {
            int end = Math.Min(i + 64, column.Length);
            ulong bits = 0;
            for (int bit = 0; i < end; i++, bit++)
                bits |= (test.Test(column[i], c) ? 1UL : 0UL) << bit;
            result[w] = bits;
        }
    }

    // Two constants don't fit ITest, so "between" gets its own loop: low <= x <= high.
    public static void FillBetween(double[] column, double low, double high, ulong[] result)
    {
        int i = 0;
        for (int w = 0; w < result.Length; w++)
        {
            int end = Math.Min(i + 64, column.Length);
            ulong bits = 0;
            for (int bit = 0; i < end; i++, bit++)
                bits |= (column[i] >= low && column[i] <= high ? 1UL : 0UL) << bit;
            result[w] = bits;
        }
    }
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
