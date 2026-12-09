// The harness builds a trading day's worth of data, loads it into your Portfolio (not timed), then
// times Risk.Run: the stress test the risk desk re-runs all day. It's identical for every level.

// Reference data for one tradable instrument.
public sealed record InstrumentRow(int Id, string Isin, string Ticker, string Name, string Exchange, string Issuer,
    string Country, string Currency, string Sector, int LotSize, decimal TickSize, DateTime? Maturity);

// The day's activity, in the order it happened: trades booked by the desks, and price updates from
// the market data feed. Exactly one of Trade / Quote is set.
public sealed record TradeEvent(string Book, int InstrumentId, double Quantity, decimal Price, decimal Commission,
    string Trader, string Strategy, string Counterparty, DateTime Time);
public sealed record QuoteEvent(int InstrumentId, double Price, double Bid, double Ask, DateTime Time);
public sealed record MarketEvent(TradeEvent Trade, QuoteEvent Quote);

public sealed record MarketData(
    List<InstrumentRow> Instruments,
    Dictionary<string, double> UsdRates,  // currency -> USD per unit
    List<string> Sectors,
    List<string> Books,
    List<MarketEvent> Events);

// A stress scenario: "tech -15%, EUR -5%". Shocks are relative moves; a missing key means 0.
public sealed record Scenario(string Name, Dictionary<string, double> SectorShocks, Dictionary<string, double> CurrencyShocks);

// Each level defines its own Portfolio; the harness only needs Portfolio.Load and Risk.Run.
public sealed record RiskInput(Portfolio Portfolio, List<Scenario> Scenarios);

// One result per scenario: the profit or loss of every book (in Books order), in USD.
public sealed record ScenarioResult(string Scenario, double[] PnlByBook);

public static class Harness
{
    static readonly string[] Currencies = ["USD", "EUR", "GBP", "JPY", "CHF", "CAD", "SEK", "AUD"];
    static readonly double[] Rates = [1.0, 1.08, 1.27, 0.0067, 1.13, 0.73, 0.095, 0.66];
    static readonly string[] SectorNames = ["Technology", "Financials", "Energy", "Healthcare", "Industrials",
        "Utilities", "Materials", "Consumer", "Telecom", "Real estate", "Government"];
    static readonly string[] Exchanges = ["XNYS", "XNAS", "XLON", "XETR", "XPAR", "XTKS", "XSWX", "OTC"];
    static readonly string[] Countries = ["US", "DE", "GB", "FR", "JP", "CH", "CA", "SE", "AU", "NL"];
    static readonly string[] Strategies = ["Carry", "Hedge", "Market making", "Relative value", "Client facilitation"];
    static readonly string[] Traders = ["akim", "bsato", "cdiaz", "dmeyer", "eolsen", "fnair", "gross", "hwu"];

    // size = open positions (one per book and instrument). One instrument per 5 positions, 40 books.
    // The day has about 3 trades per position and 5 price updates per instrument, interleaved.
    public static RiskInput Setup(int size)
    {
        var random = new Random(42);

        int instrumentCount = Math.Max(100, size / 5);
        var instruments = new List<InstrumentRow>(instrumentCount);
        for (int i = 0; i < instrumentCount; i++)
        {
            int sector = random.Next(SectorNames.Length);
            instruments.Add(new InstrumentRow(
                Id: 100_000 + i,
                Isin: $"XS{random.Next(100_000_000, 999_999_999)}{i % 10}",
                Ticker: $"T{i:D6}",
                Name: $"{SectorNames[sector]} issue {i}",
                Exchange: Exchanges[random.Next(Exchanges.Length)],
                Issuer: $"Issuer {random.Next(2000)}",
                Country: Countries[random.Next(Countries.Length)],
                Currency: Currencies[random.Next(4) == 0 ? random.Next(Currencies.Length) : random.Next(3)],
                Sector: SectorNames[sector],
                LotSize: random.Next(3) == 0 ? 100 : 1,
                TickSize: random.Next(2) == 0 ? 0.01m : 0.05m,
                Maturity: random.Next(3) == 0 ? new DateTime(2027 + random.Next(30), 6, 30) : null));
        }

        var books = Enumerable.Range(1, 40).Select(b => $"BOOK-{b:D2}").ToList();
        var rates = new Dictionary<string, double>();
        for (int i = 0; i < Currencies.Length; i++)
            rates[Currencies[i]] = Rates[i];

        // Which (book, instrument) pairs hold a position at the end of the day.
        var pairs = new HashSet<(int Book, int Instrument)>();
        while (pairs.Count < size)
            pairs.Add((random.Next(books.Count), random.Next(instrumentCount)));
        var pairList = pairs.ToList();

        // Build the day: every pair gets 1-5 trades, every instrument 5 quotes, shuffled into time order.
        var events = new List<MarketEvent>(size * 4 + instrumentCount * 5);
        foreach (var (book, instrument) in pairList)
        {
            int trades = random.Next(1, 6);
            for (int t = 0; t < trades; t++)
            {
                double quantity = random.Next(1, 200) * (random.Next(4) == 0 ? -1 : 1) * instruments[instrument].LotSize;
                events.Add(new MarketEvent(new TradeEvent(books[book], instruments[instrument].Id, quantity,
                    random.Next(500, 50_000) / 100m, random.Next(0, 2_000) / 100m, Traders[random.Next(Traders.Length)],
                    Strategies[random.Next(Strategies.Length)], $"CPTY-{random.Next(300):D3}", default), null));
            }
        }
        for (int i = 0; i < instrumentCount; i++)
            for (int q = 0; q < 5; q++)
            {
                double mid = random.Next(500, 50_000) / 100.0;
                events.Add(new MarketEvent(null, new QuoteEvent(instruments[i].Id, mid, mid - 0.01, mid + 0.01, default)));
            }
        random.Shuffle(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(events));
        var start = new DateTime(2026, 12, 7, 8, 0, 0);
        for (int i = 0; i < events.Count; i++)
        {
            var time = start.AddMilliseconds(i * 300);
            var e = events[i];
            events[i] = e.Trade != null ? e with { Trade = e.Trade with { Time = time } } : e with { Quote = e.Quote with { Time = time } };
        }

        var data = new MarketData(instruments, rates, SectorNames.ToList(), books, events);

        var scenarios = new List<Scenario>();
        for (int s = 0; s < 12; s++)
        {
            var sectorShocks = new Dictionary<string, double>();
            foreach (var sector in SectorNames)
                if (random.Next(3) > 0)
                    sectorShocks[sector] = (random.Next(-30, 11)) / 100.0;
            var currencyShocks = new Dictionary<string, double>();
            foreach (var currency in Currencies.Skip(1))
                if (random.Next(2) == 0)
                    currencyShocks[currency] = (random.Next(-10, 11)) / 100.0;
            scenarios.Add(new Scenario($"Stress {s + 1:D2}", sectorShocks, currencyShocks));
        }

        // Loading is the level's own code: it builds the portfolio the way its design wants it.
        return new RiskInput(Portfolio.Load(data), scenarios);
    }

    public static List<ScenarioResult> Execute(RiskInput input) => Risk.Run(input.Portfolio, input.Scenarios);

    public static string Describe(List<ScenarioResult> results)
    {
        long checksum = 0;
        var parts = new List<string>();
        foreach (var r in results)
        {
            double total = 0;
            int worst = 0;
            for (int b = 0; b < r.PnlByBook.Length; b++)
            {
                total += r.PnlByBook[b];
                if (r.PnlByBook[b] < r.PnlByBook[worst]) worst = b;
                checksum += (long)Math.Round(r.PnlByBook[b]) * (b + 1);
            }
            parts.Add($"{Math.Round(total / 1000):F0}k (worst BOOK-{worst + 1:D2})");
        }
        return $"{results.Count} scenarios: {string.Join(", ", parts)}, checksum {checksum}";
    }
}
