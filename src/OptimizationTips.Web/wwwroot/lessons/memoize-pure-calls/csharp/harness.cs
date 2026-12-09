// The harness builds the test data and calls your Solution. It's identical for every level,
// so the timings compare like with like. Setup is not timed; Execute is.

public enum ServiceLevel { Economy, Standard, Express, Overnight }

// One line of an open cart: it ships as one parcel. Zone 1-12 comes from the delivery address.
public sealed record CartLine(int CartId, string Sku, int Zone, int WeightGrams, ServiceLevel Service);

// The carrier's rate engine, owned by the logistics team. You can't change it, only how you call it.
//
// QuoteCents is pure: the same (zone, weight bracket, service) always gives the same price for the
// same rate card. It's also slow, because it reads the rate card the way the carrier publishes it,
// as text, every time: it walks the rule lines, parses each one, finds the first rule that matches,
// then applies the surcharge lines.
public sealed class RateEngine
{
    public const int Zones = 12;      // zones are 1..Zones
    public const int Brackets = 14;   // weight brackets are 1..Brackets

    readonly string[] rateCard;
    public int Calls { get; private set; }

    public RateEngine(string rateCard) => this.rateCard = rateCard.Split('\n', StringSplitOptions.RemoveEmptyEntries);

    // 1 kg steps up to 10 kg (brackets 1-10), then 5 kg steps up to 30 kg (brackets 11-14), the parcel limit.
    public static int BracketFor(int grams) =>
        grams <= 10_000 ? Math.Max(1, (grams + 999) / 1_000) : Math.Min(Brackets, 10 + (grams - 10_000 + 4_999) / 5_000);

    public static int BracketMaxGrams(int bracket) =>
        bracket <= 10 ? bracket * 1_000 : 10_000 + (bracket - 10) * 5_000;

    public long QuoteCents(int zone, int bracket, ServiceLevel service)
    {
        Calls++;
        if (zone < 1 || zone > Zones || bracket < 1 || bracket > Brackets) throw new ArgumentOutOfRangeException(nameof(zone));
        int grams = BracketMaxGrams(bracket);
        string serviceName = service.ToString().ToLowerInvariant();
        string ratePrefix = "rate " + serviceName + " ";

        decimal price = -1;
        foreach (var line in rateCard)
        {
            // rate  <service>  <zones a-b>  <max grams>  <base>  <per 500 g>
            if (!line.StartsWith(ratePrefix, StringComparison.Ordinal)) continue;
            var f = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var zones = f[2].Split('-');
            if (zone < int.Parse(zones[0], CultureInfo.InvariantCulture) || zone > int.Parse(zones[1], CultureInfo.InvariantCulture)) continue;
            if (grams > int.Parse(f[3], CultureInfo.InvariantCulture)) continue;
            price = decimal.Parse(f[4], CultureInfo.InvariantCulture) +
                    decimal.Parse(f[5], CultureInfo.InvariantCulture) * ((grams + 499) / 500);
            break;
        }
        if (price < 0) throw new InvalidOperationException($"No rate for zone {zone}, {grams} g, {service}.");

        decimal extra = 0;
        foreach (var line in rateCard)
        {
            // surcharge fuel <percent>% | surcharge zones <a-b> <amount> | surcharge service <name> <amount>
            if (!line.StartsWith("surcharge ", StringComparison.Ordinal)) continue;
            var f = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (f[1] == "fuel")
                extra += price * decimal.Parse(f[2].TrimEnd('%'), CultureInfo.InvariantCulture) / 100;
            else if (f[1] == "zones")
            {
                var zones = f[2].Split('-');
                if (zone >= int.Parse(zones[0], CultureInfo.InvariantCulture) && zone <= int.Parse(zones[1], CultureInfo.InvariantCulture))
                    extra += decimal.Parse(f[3], CultureInfo.InvariantCulture);
            }
            else if (f[1] == "service" && f[2] == serviceName)
                extra += decimal.Parse(f[3], CultureInfo.InvariantCulture);
        }

        return (long)Math.Round((price + extra) * 100, MidpointRounding.AwayFromZero);
    }
}

public sealed record Input(List<CartLine> Lines, string RateCard);

public static class Harness
{
    static readonly int[] ZoneSplits = [1, 4, 5, 8, 9, 12];

    // The carrier's current rate card: 3 zone groups x 4 services x 4 weight tiers, plus surcharges.
    static string RateCard()
    {
        var card = new StringBuilder();
        string[] services = ["economy", "standard", "express", "overnight"];
        int[] tiers = [2_000, 5_000, 10_000, 30_000];
        for (int g = 0; g < 3; g++)
            for (int s = 0; s < services.Length; s++)
                for (int t = 0; t < tiers.Length; t++)
                {
                    decimal basePrice = 3.90m + g * 1.75m + s * 2.40m + t * 1.10m;
                    decimal per500 = 0.20m + g * 0.05m + s * 0.08m - t * 0.03m;
                    card.Append($"rate {services[s]} {ZoneSplits[g * 2]}-{ZoneSplits[g * 2 + 1]} {tiers[t]} {basePrice.ToString(CultureInfo.InvariantCulture)} {per500.ToString(CultureInfo.InvariantCulture)}\n");
                }
        card.Append("surcharge fuel 8.5%\n");
        card.Append("surcharge zones 11-12 2.75\n");
        card.Append("surcharge service overnight 1.50\n");
        card.Append("surcharge service express 0.40\n");
        return card.ToString();
    }

    // size = cart lines to re-quote. When the carrier publishes a new rate card, every open cart's
    // shipping is quoted again. Most parcels are light, most go to nearby zones, most use Standard.
    public static Input Setup(int size)
    {
        var random = new Random(42);
        var lines = new List<CartLine>(size);
        int cart = 70_001;
        for (int i = 0; i < size; i++)
        {
            if (random.Next(3) == 0) cart++;
            int zone = random.Next(4) != 0 ? random.Next(1, 5) : random.Next(1, RateEngine.Zones + 1);
            int grams = random.Next(10) switch
            {
                < 6 => random.Next(50, 2_000),
                < 9 => random.Next(2_000, 10_000),
                _ => random.Next(10_000, 30_001),
            };
            int s = random.Next(20);
            var service = s < 5 ? ServiceLevel.Economy : s < 16 ? ServiceLevel.Standard : s < 19 ? ServiceLevel.Express : ServiceLevel.Overnight;
            lines.Add(new CartLine(cart, $"SKU-{random.Next(1, 5_000):D5}", zone, grams, service));
        }
        return new Input(lines, RateCard());
    }

    public static long[] Execute(Input input)
    {
        var rates = new RateEngine(input.RateCard); // a fresh engine: the rate card just changed
        var quotes = Solution.QuoteShipping(input.Lines, rates);
        Console.WriteLine($"Rate engine calls: {rates.Calls}");
        return quotes;
    }

    public static string Describe(long[] quotes)
    {
        long total = 0, checksum = 0;
        for (int i = 0; i < quotes.Length; i++)
        {
            total += quotes[i];
            checksum = checksum * 31 + quotes[i];
        }
        return $"{quotes.Length} lines, shipping {total / 100}.{total % 100:D2}, checksum {checksum}";
    }
}
