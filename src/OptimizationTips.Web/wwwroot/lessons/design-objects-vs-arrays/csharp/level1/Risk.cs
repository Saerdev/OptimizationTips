// The stress test: for every scenario, revalue every position under the shocked prices and add up
// the profit or loss per book.

public sealed class AppliedScenario
{
    readonly Dictionary<Sector, double> sectorShocks = new();
    readonly Dictionary<Currency, double> currencyShocks = new();

    public AppliedScenario(Scenario scenario, Portfolio portfolio)
    {
        foreach (var (name, shock) in scenario.SectorShocks)
            sectorShocks[portfolio.Sectors[name]] = shock;
        foreach (var (code, shock) in scenario.CurrencyShocks)
            currencyShocks[portfolio.Currencies[code]] = shock;
    }

    public double PnlOf(Position position)
    {
        double value = position.MarketValueUsd;
        double shocked = value
            * (1 + sectorShocks.GetValueOrDefault(position.Instrument.Sector))
            * (1 + currencyShocks.GetValueOrDefault(position.Instrument.Currency));
        return shocked - value;
    }
}

public static class Risk
{
    public static List<ScenarioResult> Run(Portfolio portfolio, List<Scenario> scenarios)
    {
        var results = new List<ScenarioResult>();
        foreach (var scenario in scenarios)
        {
            var applied = new AppliedScenario(scenario, portfolio);
            var pnlByBook = new Dictionary<Book, double>();
            foreach (var position in portfolio.Positions)
                pnlByBook[position.Book] = pnlByBook.GetValueOrDefault(position.Book) + applied.PnlOf(position);

            results.Add(new ScenarioResult(scenario.Name,
                portfolio.Books.Select(b => pnlByBook.GetValueOrDefault(b)).ToArray()));
        }
        return results;
    }
}
