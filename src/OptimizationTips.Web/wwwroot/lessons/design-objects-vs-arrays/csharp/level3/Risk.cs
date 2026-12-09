// The stress test over columns, in one pass: each position's three hot fields are read once, its
// value computed once, and then applied to all scenarios while it's in registers.

public static class Risk
{
    public static List<ScenarioResult> Run(Portfolio portfolio, List<Scenario> scenarios)
    {
        var positions = portfolio.Positions;
        int count = positions.Count;
        int[] book = positions.Book, instrumentOf = positions.Instrument;
        double[] quantity = positions.Quantity;
        double[] lastPrice = portfolio.Instruments.LastPrice;
        int[] currency = portfolio.Instruments.Currency, sector = portfolio.Instruments.Sector;
        double[] usdRates = portfolio.UsdRates;
        int s = scenarios.Count, books = portfolio.BookCodes.Length;

        // The shock factors laid out the way the inner loop reads them: for one sector (or
        // currency), the factors of all scenarios side by side. 1 + shock is computed here once.
        var sectorFactor = new double[portfolio.SectorNames.Length * s];
        var currencyFactor = new double[portfolio.CurrencyCodes.Length * s];
        for (int k = 0; k < s; k++)
        {
            var sectorShock = new double[portfolio.SectorNames.Length];
            foreach (var (name, shock) in scenarios[k].SectorShocks)
                sectorShock[portfolio.SectorIndex(name)] = shock;
            for (int x = 0; x < sectorShock.Length; x++)
                sectorFactor[x * s + k] = 1 + sectorShock[x];

            var currencyShock = new double[portfolio.CurrencyCodes.Length];
            foreach (var (code, shock) in scenarios[k].CurrencyShocks)
                currencyShock[portfolio.CurrencyIndex(code)] = shock;
            for (int x = 0; x < currencyShock.Length; x++)
                currencyFactor[x * s + k] = 1 + currencyShock[x];
        }

        // pnl[book * s + k]: one row per book, one column per scenario. Every (book, scenario)
        // total still adds its positions in the same order as before, so the sums are identical.
        var pnl = new double[books * s];
        for (int p = 0; p < count; p++)
        {
            int i = instrumentOf[p];
            int c = currency[i];
            double value = quantity[p] * lastPrice[i] * usdRates[c];
            var sectorRow = sectorFactor.AsSpan(sector[i] * s, s);
            var currencyRow = currencyFactor.AsSpan(c * s, s);
            var pnlRow = pnl.AsSpan(book[p] * s, s);
            for (int k = 0; k < s; k++)
                pnlRow[k] += value * sectorRow[k] * currencyRow[k] - value;
        }

        var results = new List<ScenarioResult>(s);
        for (int k = 0; k < s; k++)
        {
            var pnlByBook = new double[books];
            for (int b = 0; b < books; b++)
                pnlByBook[b] = pnl[b * s + k];
            results.Add(new ScenarioResult(scenarios[k].Name, pnlByBook));
        }
        return results;
    }
}
