// Struct of arrays: one array per field. The risk run reads only the hot columns (Book, Instrument,
// Quantity for positions; LastPrice, Currency, Sector for instruments), so it streams through
// 16 bytes per position instead of a whole record. Everything else is still here, in its own arrays.

public sealed class InstrumentTable
{
    // Hot: read by the stress test for every position.
    public double[] LastPrice;
    public int[] Currency;        // index into Portfolio.CurrencyCodes / UsdRates
    public int[] Sector;          // index into Portfolio.SectorNames

    // Cold: reference data and the rest of the quote.
    public int[] Id;
    public string[] Isin, Ticker, Exchange, Issuer, Country;
    public string[] Name;
    public int[] LotSize;
    public decimal[] TickSize;
    public DateTime?[] Maturity;
    public double[] Bid, Ask;
    public DateTime[] QuoteTime;

    public InstrumentTable(int count)
    {
        LastPrice = new double[count]; Currency = new int[count]; Sector = new int[count];
        Id = new int[count]; Isin = new string[count]; Name = new string[count]; LotSize = new int[count];
        Ticker = new string[count]; Exchange = new string[count]; Issuer = new string[count]; Country = new string[count];
        TickSize = new decimal[count]; Maturity = new DateTime?[count];
        Bid = new double[count]; Ask = new double[count]; QuoteTime = new DateTime[count];
    }
}

public sealed class PositionTable
{
    public int Count;

    // Hot.
    public int[] Book;            // index into Portfolio.BookCodes
    public int[] Instrument;      // index into InstrumentTable
    public double[] Quantity;

    // Cold: bookkeeping the risk run never reads.
    public decimal[] AverageCost;
    public decimal[] RealizedPnl;
    public decimal[] Commissions;
    public DateTime[] OpenedAt;
    public string[] LastTrader, Strategy, LastCounterparty;
    public DateTime[] LastUpdated;
    public int[] TradeCount;

    public PositionTable(int capacity)
    {
        Book = new int[capacity]; Instrument = new int[capacity]; Quantity = new double[capacity];
        AverageCost = new decimal[capacity]; RealizedPnl = new decimal[capacity];
        OpenedAt = new DateTime[capacity]; LastTrader = new string[capacity]; TradeCount = new int[capacity];
        Commissions = new decimal[capacity]; Strategy = new string[capacity]; LastCounterparty = new string[capacity];
        LastUpdated = new DateTime[capacity];
    }

    public int Add(int book, int instrument)
    {
        Book[Count] = book;
        Instrument[Count] = instrument;
        return Count++;
    }

    public void Apply(int p, double quantity, decimal price, decimal commission, string trader, string strategy,
        string counterparty, DateTime time)
    {
        if (TradeCount[p] == 0)
            OpenedAt[p] = time;
        TradeCount[p]++;
        LastTrader[p] = trader;
        Strategy[p] ??= strategy;
        LastCounterparty[p] = counterparty;
        LastUpdated[p] = time;
        Commissions[p] += commission;

        double current = Quantity[p];
        double newQuantity = current + quantity;
        if (current == 0 || Math.Sign(quantity) == Math.Sign(current))
        {
            AverageCost[p] = newQuantity == 0 ? 0 :
                (AverageCost[p] * (decimal)current + price * (decimal)quantity) / (decimal)newQuantity;
        }
        else
        {
            RealizedPnl[p] += (price - AverageCost[p]) * (decimal)Math.Min(Math.Abs(quantity), Math.Abs(current)) * Math.Sign(current);
            if (Math.Sign(newQuantity) != Math.Sign(current))
                AverageCost[p] = price;
        }
        Quantity[p] = newQuantity;
    }

    // Reorders every column by `order` (order[newRow] = oldRow).
    public PositionTable Reordered(int[] order)
    {
        var sorted = new PositionTable(order.Length) { Count = order.Length };
        for (int row = 0; row < order.Length; row++)
        {
            int old = order[row];
            sorted.Book[row] = Book[old]; sorted.Instrument[row] = Instrument[old]; sorted.Quantity[row] = Quantity[old];
            sorted.AverageCost[row] = AverageCost[old]; sorted.RealizedPnl[row] = RealizedPnl[old];
            sorted.OpenedAt[row] = OpenedAt[old]; sorted.LastTrader[row] = LastTrader[old]; sorted.TradeCount[row] = TradeCount[old];
            sorted.Commissions[row] = Commissions[old]; sorted.Strategy[row] = Strategy[old];
            sorted.LastCounterparty[row] = LastCounterparty[old]; sorted.LastUpdated[row] = LastUpdated[old];
        }
        return sorted;
    }
}

public struct TradeRecord
{
    public int Position;          // row in Portfolio.Positions
    public double Quantity;
    public decimal Price;
    public decimal Commission;
    public string Trader;
    public string Strategy;
    public string Counterparty;
    public DateTime Time;
}

public sealed class Portfolio
{
    public string[] BookCodes { get; private set; }
    public string[] SectorNames { get; private set; }
    public string[] CurrencyCodes { get; private set; }
    public double[] UsdRates { get; private set; }
    public InstrumentTable Instruments { get; private set; }
    public PositionTable Positions { get; private set; }
    public List<TradeRecord> Trades { get; } = new();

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

        var instruments = new InstrumentTable(data.Instruments.Count);
        var instrumentIndex = new Dictionary<int, int>(data.Instruments.Count);
        for (int i = 0; i < data.Instruments.Count; i++)
        {
            var row = data.Instruments[i];
            instruments.Id[i] = row.Id;
            instruments.Isin[i] = row.Isin;
            instruments.Name[i] = row.Name;
            instruments.Ticker[i] = row.Ticker;
            instruments.Exchange[i] = row.Exchange;
            instruments.Issuer[i] = row.Issuer;
            instruments.Country[i] = row.Country;
            instruments.TickSize[i] = row.TickSize;
            instruments.Maturity[i] = row.Maturity;
            instruments.LotSize[i] = row.LotSize;
            instruments.Currency[i] = portfolio.CurrencyIndex(row.Currency);
            instruments.Sector[i] = portfolio.SectorIndex(row.Sector);
            instrumentIndex[row.Id] = i;
        }

        var bookIndex = new Dictionary<string, int>();
        for (int b = 0; b < portfolio.BookCodes.Length; b++)
            bookIndex[portfolio.BookCodes[b]] = b;

        int tradeCount = data.Events.Count(e => e.Trade != null);
        var positions = new PositionTable(tradeCount);
        var positionIndex = new Dictionary<(int Book, int Instrument), int>();
        foreach (var e in data.Events)
        {
            if (e.Quote != null)
            {
                int i = instrumentIndex[e.Quote.InstrumentId];
                instruments.LastPrice[i] = e.Quote.Price;
                instruments.Bid[i] = e.Quote.Bid;
                instruments.Ask[i] = e.Quote.Ask;
                instruments.QuoteTime[i] = e.Quote.Time;
                continue;
            }

            var key = (bookIndex[e.Trade.Book], instrumentIndex[e.Trade.InstrumentId]);
            if (!positionIndex.TryGetValue(key, out int p))
            {
                p = positions.Add(key.Item1, key.Item2);
                positionIndex[key] = p;
            }
            portfolio.Trades.Add(new TradeRecord
            {
                Position = p, Quantity = e.Trade.Quantity, Price = e.Trade.Price, Commission = e.Trade.Commission,
                Trader = e.Trade.Trader, Strategy = e.Trade.Strategy, Counterparty = e.Trade.Counterparty, Time = e.Trade.Time,
            });
            var t = e.Trade;
            positions.Apply(p, t.Quantity, t.Price, t.Commission, t.Trader, t.Strategy, t.Counterparty, t.Time);
        }

        // By ISIN, then by book, like the report; the trade log is renumbered to match.
        int[] order = Enumerable.Range(0, positions.Count)
            .OrderBy(p => instruments.Isin[positions.Instrument[p]], StringComparer.Ordinal)
            .ThenBy(p => portfolio.BookCodes[positions.Book[p]], StringComparer.Ordinal)
            .ToArray();
        var newIndex = new int[order.Length];
        for (int row = 0; row < order.Length; row++)
            newIndex[order[row]] = row;
        foreach (ref var trade in CollectionsMarshal.AsSpan(portfolio.Trades))
            trade.Position = newIndex[trade.Position];

        portfolio.Instruments = instruments;
        portfolio.Positions = positions.Reordered(order);
        return portfolio;
    }
}
