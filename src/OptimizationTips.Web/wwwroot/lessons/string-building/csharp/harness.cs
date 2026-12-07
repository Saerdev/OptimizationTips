// The harness builds the test data and calls your Solution. It's identical for every level,
// so the timings compare like with like. Setup is not timed; Execute is.

public sealed class Customer
{
    public string CustomerNumber { get; init; } = "";
    public string Name { get; init; } = "";
    public string Email { get; init; } = "";
    public string Street { get; init; } = "";
    public string City { get; init; } = "";
    public string Country { get; init; } = "";
}

public static class Harness
{
    static readonly string[] FirstNames = ["Ava", "Liam", "Noah", "Mia", "Zoe", "Omar", "Priya", "Lucas", "Sofia", "Kenji", "Amara", "Diego"];
    static readonly string[] LastNames = ["Chen", "Smith", "Garcia", "Okafor", "Novak", "Patel", "Kim", "Silva", "Jensen", "Haddad"];
    static readonly string[] Streets = ["Maple Avenue", "Harbour Road", "Station Street", "Elm Close", "Kings Parade", "Mill Lane", "Riverside Drive"];
    static readonly (string City, string Country)[] Places =
        [("Lisbon", "Portugal"), ("Toronto", "Canada"), ("Leeds", "United Kingdom"), ("Austin", "United States"),
         ("Lyon", "France"), ("Osaka", "Japan"), ("Melbourne", "Australia"), ("Utrecht", "Netherlands")];

    // size = number of customers, i.e. rows in the CSV.
    public static List<Customer> Setup(int size)
    {
        var random = new Random(42);
        var customers = new List<Customer>(size);
        for (int i = 0; i < size; i++)
        {
            string first = FirstNames[random.Next(FirstNames.Length)];
            string last = LastNames[random.Next(LastNames.Length)];
            var place = Places[random.Next(Places.Length)];
            customers.Add(new Customer
            {
                CustomerNumber = "C-" + (100_000 + i),
                Name = first + " " + last,
                Email = $"{first.ToLowerInvariant()}.{last.ToLowerInvariant()}{random.Next(10, 99)}@example.com",
                Street = $"{random.Next(1, 300)} {Streets[random.Next(Streets.Length)]}",
                City = place.City,
                Country = place.Country,
            });
        }
        return customers;
    }

    public static string Execute(List<Customer> customers) => Solution.ExportMailingList(customers);

    public static string Describe(string csv)
    {
        long checksum = 0;
        int lines = 0;
        for (int i = 0; i < csv.Length; i++)
        {
            checksum += csv[i] * (i % 31 + 1);
            if (csv[i] == '\n') lines++;
        }

        var trimmed = csv.TrimEnd('\n');
        var lastLine = trimmed[(trimmed.LastIndexOf('\n') + 1)..];
        return $"{lines} lines, {csv.Length} chars, checksum {checksum}, last row: {lastLine}";
    }
}
