// The stress test over arrays of structs. Shocks are looked up by index, results are a double per book.

public static class Risk
{
    public static List<ScenarioResult> Run(Portfolio portfolio, List<Scenario> scenarios)
    {
        var results = new List<ScenarioResult>();
        var instruments = portfolio.Instruments;
        var positions = portfolio.Positions;
        var usdRates = portfolio.UsdRates;

        foreach (var scenario in scenarios)
        {
            // Resolve the scenario's names to indexes once, not once per position.
            var sectorShock = new double[portfolio.SectorNames.Length];
            foreach (var (name, shock) in scenario.SectorShocks)
                sectorShock[portfolio.SectorIndex(name)] = shock;
            var currencyShock = new double[portfolio.CurrencyCodes.Length];
            foreach (var (code, shock) in scenario.CurrencyShocks)
                currencyShock[portfolio.CurrencyIndex(code)] = shock;

            var pnlByBook = new double[portfolio.BookCodes.Length];
            for (int i = 0; i < positions.Length; i++)
            {
                // `ref` reads the struct where it lives in the array instead of copying all 112 bytes.
                ref readonly PositionRecord position = ref positions[i];
                ref readonly InstrumentRecord instrument = ref instruments[position.Instrument];

                double value = position.Quantity * instrument.LastPrice * usdRates[instrument.Currency];
                double shocked = value
                    * (1 + sectorShock[instrument.Sector])
                    * (1 + currencyShock[instrument.Currency]);
                pnlByBook[position.Book] += shocked - value;
            }

            results.Add(new ScenarioResult(scenario.Name, pnlByBook));
        }
        return results;
    }
}
