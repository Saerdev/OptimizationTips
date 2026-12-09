// CHANGE REQUEST: the rules now use two new operators, "in" (Value is an object[] of
// allowed values) and "between" (Value is object[] { low, high }, both ends included).
//
// The harness builds a batch of card transactions and the fraud team's rules, then calls
// RuleEngine.Screen. It's identical for every level. Setup is not timed; Execute is.

public enum MerchantCategory
{
    Groceries, Restaurants, Fuel, Travel, Electronics, Clothing,
    GiftCards, Crypto, Pharmacy, Streaming, Gaming, Jewelry,
}

public enum Channel { Web, App, Pos }

public enum CustomerTier { Basic, Plus, Gold }

// One card transaction, the way the payments service hands it to fraud screening.
public sealed class Transaction
{
    public int Id { get; init; }
    public double Amount { get; init; }              // in the card's billing currency
    public string Currency { get; init; } = "";      // ISO 4217: USD, EUR, ...
    public string Country { get; init; } = "";       // ISO 3166 code of the merchant
    public MerchantCategory MerchantCategory { get; init; }
    public Channel Channel { get; init; }
    public CustomerTier CustomerTier { get; init; }
    public bool IsInternational { get; init; }
    public int Hour { get; init; }                   // local hour of day, 0-23
    public int CardAgeDays { get; init; }
    public int AccountAgeDays { get; init; }
    public int AttemptsLastHour { get; init; }
}

// The rules are data: the fraud team edits them in an admin screen and they arrive as JSON,
// deserialized into these records. Kind is "all", "any", "not" or "compare". Enum values are
// written by name ("Electronics"), like they are in the JSON.
public sealed record Condition(string Kind, string Field, string Op, object Value, Condition[] Children)
{
    public static Condition Where(string field, string op, object value) => new("compare", field, op, value, []);
    public static Condition All(params Condition[] children) => new("all", null, null, null, children);
    public static Condition Any(params Condition[] children) => new("any", null, null, null, children);
    public static Condition Not(Condition child) => new("not", null, null, null, [child]);
}

// Rules are checked in order; the first one that matches decides the outcome.
public sealed record RuleDefinition(string Name, string Outcome, Condition When);

public sealed record Input(List<Transaction> Transactions, RuleDefinition[] Rules);

public static class FraudRules
{
    // Spending limit before a transaction needs review, per category, for Basic / Plus / Gold.
    static readonly (string Category, int[] Limits)[] SpendingLimits =
    [
        ("Groceries", [400, 800, 1500]), ("Restaurants", [300, 600, 1200]), ("Fuel", [150, 250, 400]),
        ("Travel", [1200, 2500, 5000]), ("Electronics", [600, 1200, 2500]), ("Clothing", [500, 1000, 2000]),
        ("GiftCards", [100, 250, 500]), ("Crypto", [200, 500, 1000]), ("Pharmacy", [300, 600, 1000]),
        ("Streaming", [50, 100, 200]), ("Gaming", [150, 300, 600]), ("Jewelry", [800, 1500, 3000]),
    ];

    public static readonly RuleDefinition[] All = Build();

    static RuleDefinition[] Build()
    {
        var W = Condition.Where;
        var rules = new List<RuleDefinition>
        {
            new("sanctioned-country", "decline",
                W("Country", "in", new object[] { "KP", "IR", "SY", "CU" })),
            new("velocity", "decline", W("AttemptsLastHour", ">=", 6)),
            new("card-testing", "decline", Condition.All(W("Amount", "<", 2.0), W("AttemptsLastHour", ">=", 3))),
            new("new-card-big-amount", "review", Condition.All(W("CardAgeDays", "<", 3), W("Amount", ">", 800.0))),
            new("night-international", "review",
                Condition.All(W("IsInternational", "==", true), W("Hour", "<", 5), W("Amount", ">", 300.0))),
            // New: card-not-present spending in the small hours, in a band that stays under the review limits.
            new("night-online-mid-value", "review",
                Condition.All(W("Hour", "between", new object[] { 1, 4 }), W("Channel", "in", new object[] { "Web", "App" }),
                    W("Amount", "between", new object[] { 250.0, 600.0 }))),
            new("new-account-risky-category", "review",
                Condition.All(W("MerchantCategory", "in", new object[] { "GiftCards", "Crypto", "Jewelry" }), W("AccountAgeDays", "<", 30))),
            new("crypto-on-web", "review",
                Condition.All(W("MerchantCategory", "==", "Crypto"), W("Channel", "==", "Web"), Condition.Not(W("CustomerTier", "==", "Gold")))),
            new("foreign-currency", "review",
                Condition.All(W("IsInternational", "==", true),
                    Condition.Not(W("Currency", "in", new object[] { "USD", "EUR", "GBP" })),
                    W("Amount", ">", 150.0))),
            new("new-account-electronics", "review",
                Condition.All(W("AccountAgeDays", "<", 14), W("MerchantCategory", "==", "Electronics"), W("Amount", ">", 400.0))),
        };

        string[] tiers = ["Basic", "Plus", "Gold"];
        foreach (var (category, limits) in SpendingLimits)
            for (int t = 0; t < tiers.Length; t++)
                rules.Add(new($"limit-{category}-{tiers[t]}".ToLowerInvariant(), "review",
                    Condition.All(W("MerchantCategory", "==", category), W("CustomerTier", "==", tiers[t]), W("Amount", ">", (double)limits[t]))));

        rules.Add(new("trusted-gold", "approve", Condition.All(W("CustomerTier", "==", "Gold"), W("AccountAgeDays", ">", 365))));
        rules.Add(new("small-in-store", "approve", Condition.All(W("Channel", "==", "Pos"), W("Amount", "<", 50.0))));
        return [.. rules];
    }
}

public static class Harness
{
    // size = transactions in one screening batch (a few seconds of traffic at peak).
    public static Input Setup(int size)
    {
        var random = new Random(42);
        string[] countries = ["GB", "DE", "FR", "CA", "MX", "BR", "IN", "JP", "NG", "AU", "ES"];
        string[] sanctioned = ["KP", "IR", "SY", "CU"];
        string[] currencies = ["USD", "EUR", "GBP", "JPY", "BRL", "INR", "MXN"];
        Channel[] channels = [Channel.Web, Channel.App, Channel.Pos, Channel.Pos];
        CustomerTier[] tiers = [CustomerTier.Basic, CustomerTier.Basic, CustomerTier.Plus, CustomerTier.Gold];

        var transactions = new List<Transaction>(size);
        for (int i = 0; i < size; i++)
        {
            bool international = random.Next(100) < 18;
            transactions.Add(new Transaction
            {
                Id = i + 1,
                Amount = Math.Round(Math.Exp(random.NextDouble() * 8.2 - 0.5), 2), // $0.61 to about $2,200
                Currency = international ? currencies[random.Next(currencies.Length)] : "USD",
                Country = random.Next(1000) < 3 ? sanctioned[random.Next(sanctioned.Length)]
                    : international ? countries[random.Next(countries.Length)] : "US",
                MerchantCategory = (MerchantCategory)random.Next(12),
                Channel = channels[random.Next(channels.Length)],
                CustomerTier = tiers[random.Next(tiers.Length)],
                IsInternational = international,
                Hour = random.Next(24),
                CardAgeDays = random.Next(100) < 5 ? random.Next(3) : random.Next(3, 1500),
                AccountAgeDays = random.Next(100) < 10 ? random.Next(30) : random.Next(30, 3000),
                AttemptsLastHour = random.Next(100) < 4 ? random.Next(3, 10) : random.Next(3),
            });
        }
        return new Input(transactions, FraudRules.All);
    }

    public static int[] Execute(Input input) => RuleEngine.Screen(input.Transactions, input.Rules);

    // matched[i] = index of the first rule that matched transaction i, or -1 (approved by default).
    public static string Describe(int[] matched)
    {
        var rules = FraudRules.All;
        var hits = new int[rules.Length];
        int declined = 0, review = 0, approved = 0;
        long checksum = 0;
        for (int i = 0; i < matched.Length; i++)
        {
            int r = matched[i];
            string outcome = r < 0 ? "approve" : rules[r].Outcome;
            if (r >= 0) hits[r]++;
            if (outcome == "decline") declined++;
            else if (outcome == "review") review++;
            else approved++;
            checksum += (i % 9973 + 1) * (long)(r + 2);
        }
        int rulesHit = hits.Count(h => h > 0);
        int busiest = Array.IndexOf(hits, hits.Max());
        return $"{matched.Length} transactions, {rules.Length} rules: {declined} declined, {review} review, {approved} approved; " +
               $"{rulesHit} rules fired, busiest '{rules[busiest].Name}' ({hits[busiest]}), checksum {checksum}";
    }
}
