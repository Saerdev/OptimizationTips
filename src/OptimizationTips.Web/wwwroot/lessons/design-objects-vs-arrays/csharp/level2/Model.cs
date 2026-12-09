// The same domain as plain structs in arrays. A reference to another object becomes the index of a
// row in another array: Position.Instrument is a slot in Instruments, Instrument.Currency a slot in
// UsdRates, and so on. The latest quote lives inline in the instrument row.

public struct InstrumentRecord
{
    public int Id;
    public string Isin;
    public string Ticker;
    public string Name;
    public string Exchange;
    public string Issuer;
    public string Country;
    public int Currency;          // index into Portfolio.CurrencyCodes / UsdRates
    public int Sector;            // index into Portfolio.SectorNames
    public int LotSize;
    public decimal TickSize;
    public DateTime? Maturity;
    public double LastPrice;      // the latest quote, updated in place
    public double Bid;
    public double Ask;
    public DateTime QuoteTime;
}

public struct TradeRecord
{
    public int Position;          // index into Portfolio.Positions
    public double Quantity;
    public decimal Price;
    public decimal Commission;
    public string Trader;
    public string Strategy;
    public string Counterparty;
    public DateTime Time;
}

public struct PositionRecord
{
    public int Book;              // index into Portfolio.BookCodes
    public int Instrument;        // index into Portfolio.Instruments
    public double Quantity;
    public decimal AverageCost;
    public decimal RealizedPnl;
    public decimal Commissions;
    public DateTime OpenedAt;
    public string LastTrader;
    public string Strategy;
    public string LastCounterparty;
    public DateTime LastUpdated;
    public int TradeCount;

    public void Apply(in TradeRecord trade)
    {
        if (TradeCount == 0)
            OpenedAt = trade.Time;
        TradeCount++;
        LastTrader = trade.Trader;
        Strategy ??= trade.Strategy;
        LastCounterparty = trade.Counterparty;
        LastUpdated = trade.Time;
        Commissions += trade.Commission;

        double newQuantity = Quantity + trade.Quantity;
        if (Quantity == 0 || Math.Sign(trade.Quantity) == Math.Sign(Quantity))
        {
            AverageCost = newQuantity == 0 ? 0 :
                (AverageCost * (decimal)Quantity + trade.Price * (decimal)trade.Quantity) / (decimal)newQuantity;
        }
        else
        {
            RealizedPnl += (trade.Price - AverageCost) * (decimal)Math.Min(Math.Abs(trade.Quantity), Math.Abs(Quantity)) * Math.Sign(Quantity);
            if (Math.Sign(newQuantity) != Math.Sign(Quantity))
                AverageCost = trade.Price;
        }
        Quantity = newQuantity;
    }
}

public sealed class Portfolio
{
    public string[] BookCodes { get; private set; }
    public string[] SectorNames { get; private set; }
    public string[] CurrencyCodes { get; private set; }
    public double[] UsdRates { get; private set; }
    public InstrumentRecord[] Instruments { get; private set; }
    public PositionRecord[] Positions { get; private set; }
    public List<TradeRecord> Trades { get; } = new();   // the day's trade log, in time order

    public int SectorIndex(string name) => Array.IndexOf(SectorNames, name);
    public int CurrencyIndex(string code) => Array.IndexOf(CurrencyCodes, code);

    public static Portfolio Load(MarketData data)
    {
        var portfolio = new Portfolio
        {
            BookCodes = data.Books.ToArray(),
            SectorNames = data.Sectors.ToArray(),
            CurrencyCodes = data.UsdRates.Keys.ToArray(),
            UsdRates = data.UsdRates.Values.ToArray(),
        };

        var instruments = new InstrumentRecord[data.Instruments.Count];
        var instrumentIndex = new Dictionary<int, int>(data.Instruments.Count);
        for (int i = 0; i < instruments.Length; i++)
        {
            var row = data.Instruments[i];
            instruments[i] = new InstrumentRecord
            {
                Id = row.Id, Isin = row.Isin, Ticker = row.Ticker, Name = row.Name, Exchange = row.Exchange,
                Issuer = row.Issuer, Country = row.Country, LotSize = row.LotSize, TickSize = row.TickSize, Maturity = row.Maturity,
                Currency = portfolio.CurrencyIndex(row.Currency),
                Sector = portfolio.SectorIndex(row.Sector),
            };
            instrumentIndex[row.Id] = i;
        }

        var bookIndex = new Dictionary<string, int>();
        for (int b = 0; b < portfolio.BookCodes.Length; b++)
            bookIndex[portfolio.BookCodes[b]] = b;

        var positions = new List<PositionRecord>();
        var positionIndex = new Dictionary<(int Book, int Instrument), int>();
        foreach (var e in data.Events)
        {
            if (e.Quote != null)
            {
                ref var instrument = ref instruments[instrumentIndex[e.Quote.InstrumentId]];
                instrument.LastPrice = e.Quote.Price;
                instrument.Bid = e.Quote.Bid;
                instrument.Ask = e.Quote.Ask;
                instrument.QuoteTime = e.Quote.Time;
                continue;
            }

            var key = (bookIndex[e.Trade.Book], instrumentIndex[e.Trade.InstrumentId]);
            if (!positionIndex.TryGetValue(key, out int p))
            {
                p = positions.Count;
                positions.Add(new PositionRecord { Book = key.Item1, Instrument = key.Item2 });
                positionIndex[key] = p;
            }
            var trade = new TradeRecord
            {
                Position = p, Quantity = e.Trade.Quantity, Price = e.Trade.Price, Commission = e.Trade.Commission,
                Trader = e.Trade.Trader, Strategy = e.Trade.Strategy, Counterparty = e.Trade.Counterparty, Time = e.Trade.Time,
            };
            portfolio.Trades.Add(trade);
            CollectionsMarshal.AsSpan(positions)[p].Apply(trade);
        }

        // Same order as the report: by ISIN, then by book. Sorting moves rows, so the trade log's
        // position indexes are renumbered to match.
        int[] order = Enumerable.Range(0, positions.Count)
            .OrderBy(i => instruments[positions[i].Instrument].Isin, StringComparer.Ordinal)
            .ThenBy(i => portfolio.BookCodes[positions[i].Book], StringComparer.Ordinal)
            .ToArray();
        var sorted = new PositionRecord[order.Length];
        var newIndex = new int[order.Length];
        for (int rank = 0; rank < order.Length; rank++)
        {
            sorted[rank] = positions[order[rank]];
            newIndex[order[rank]] = rank;
        }
        foreach (ref var trade in CollectionsMarshal.AsSpan(portfolio.Trades))
            trade.Position = newIndex[trade.Position];

        portfolio.Instruments = instruments;
        portfolio.Positions = sorted;
        return portfolio;
    }
}
