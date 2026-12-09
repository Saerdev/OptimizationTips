// The domain model: small classes that reference each other, the way the business talks about them.

public sealed class Currency
{
    public string Code { get; init; }
    public double UsdRate { get; init; }      // USD per unit
}

public sealed class Sector
{
    public string Name { get; init; }
}

public sealed class Book
{
    public string Code { get; init; }         // "BOOK-07": one trading desk's positions
}

// The latest price from the market data feed. Quotes are immutable: each update is a new object.
public sealed class Quote
{
    public double Price { get; init; }
    public double Bid { get; init; }
    public double Ask { get; init; }
    public DateTime Time { get; init; }
}

public sealed class Instrument
{
    public int Id { get; init; }
    public string Isin { get; init; }
    public string Ticker { get; init; }
    public string Name { get; init; }
    public string Exchange { get; init; }
    public string Issuer { get; init; }
    public string Country { get; init; }
    public Currency Currency { get; init; }
    public Sector Sector { get; init; }
    public int LotSize { get; init; }
    public decimal TickSize { get; init; }
    public DateTime? Maturity { get; init; }
    public Quote LastQuote { get; set; }

    public double LastPrice => LastQuote.Price;
}

public sealed class Trade
{
    public double Quantity { get; init; }
    public decimal Price { get; init; }
    public decimal Commission { get; init; }
    public string Trader { get; init; }
    public string Strategy { get; init; }
    public string Counterparty { get; init; }
    public DateTime Time { get; init; }
}

// How much of one instrument one book holds, with the trades that got it there.
public sealed class Position
{
    public Book Book { get; init; }
    public Instrument Instrument { get; init; }
    public List<Trade> Trades { get; } = new();
    public double Quantity { get; private set; }
    public decimal AverageCost { get; private set; }
    public decimal RealizedPnl { get; private set; }
    public decimal Commissions { get; private set; }
    public DateTime OpenedAt { get; private set; }
    public string LastTrader { get; private set; }
    public string Strategy { get; private set; }
    public string LastCounterparty { get; private set; }
    public DateTime LastUpdated { get; private set; }

    public double MarketValueUsd => Quantity * Instrument.LastPrice * Instrument.Currency.UsdRate;

    public void Apply(Trade trade)
    {
        if (Trades.Count == 0)
            OpenedAt = trade.Time;
        Trades.Add(trade);
        LastTrader = trade.Trader;
        Strategy ??= trade.Strategy;
        LastCounterparty = trade.Counterparty;
        LastUpdated = trade.Time;
        Commissions += trade.Commission;

        double newQuantity = Quantity + trade.Quantity;
        if (Quantity == 0 || Math.Sign(trade.Quantity) == Math.Sign(Quantity))
        {
            // Adding to the position: the average cost moves towards the trade price.
            AverageCost = newQuantity == 0 ? 0 :
                (AverageCost * (decimal)Quantity + trade.Price * (decimal)trade.Quantity) / (decimal)newQuantity;
        }
        else
        {
            // Reducing it: the difference to the average cost is realized.
            RealizedPnl += (trade.Price - AverageCost) * (decimal)Math.Min(Math.Abs(trade.Quantity), Math.Abs(Quantity)) * Math.Sign(Quantity);
            if (Math.Sign(newQuantity) != Math.Sign(Quantity))
                AverageCost = trade.Price;
        }
        Quantity = newQuantity;
    }
}

public sealed class Portfolio
{
    public List<Book> Books { get; } = new();
    public Dictionary<string, Sector> Sectors { get; } = new();
    public Dictionary<string, Currency> Currencies { get; } = new();
    public Dictionary<int, Instrument> Instruments { get; } = new();
    public List<Position> Positions { get; private set; } = new();

    // Replays the day: reference data first, then every trade and quote in the order it happened.
    public static Portfolio Load(MarketData data)
    {
        var portfolio = new Portfolio();
        foreach (var code in data.Books)
            portfolio.Books.Add(new Book { Code = code });
        foreach (var name in data.Sectors)
            portfolio.Sectors[name] = new Sector { Name = name };
        foreach (var (code, rate) in data.UsdRates)
            portfolio.Currencies[code] = new Currency { Code = code, UsdRate = rate };
        foreach (var row in data.Instruments)
        {
            portfolio.Instruments[row.Id] = new Instrument
            {
                Id = row.Id, Isin = row.Isin, Ticker = row.Ticker, Name = row.Name, Exchange = row.Exchange,
                Issuer = row.Issuer, Country = row.Country, LotSize = row.LotSize, TickSize = row.TickSize, Maturity = row.Maturity,
                Currency = portfolio.Currencies[row.Currency],
                Sector = portfolio.Sectors[row.Sector],
            };
        }

        var books = portfolio.Books.ToDictionary(b => b.Code);
        var positions = new Dictionary<(Book, Instrument), Position>();
        foreach (var e in data.Events)
        {
            if (e.Quote != null)
            {
                portfolio.Instruments[e.Quote.InstrumentId].LastQuote = new Quote
                {
                    Price = e.Quote.Price, Bid = e.Quote.Bid, Ask = e.Quote.Ask, Time = e.Quote.Time,
                };
                continue;
            }

            var book = books[e.Trade.Book];
            var instrument = portfolio.Instruments[e.Trade.InstrumentId];
            if (!positions.TryGetValue((book, instrument), out var position))
            {
                position = new Position { Book = book, Instrument = instrument };
                positions[(book, instrument)] = position;
            }
            position.Apply(new Trade
            {
                Quantity = e.Trade.Quantity, Price = e.Trade.Price, Commission = e.Trade.Commission, Trader = e.Trade.Trader,
                Strategy = e.Trade.Strategy, Counterparty = e.Trade.Counterparty, Time = e.Trade.Time,
            });
        }

        // The risk report lists positions by ISIN, then by book.
        portfolio.Positions = positions.Values
            .OrderBy(p => p.Instrument.Isin, StringComparer.Ordinal)
            .ThenBy(p => p.Book.Code, StringComparer.Ordinal)
            .ToList();
        return portfolio;
    }
}
