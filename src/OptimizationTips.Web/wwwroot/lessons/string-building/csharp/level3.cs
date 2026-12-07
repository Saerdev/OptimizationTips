public static class Solution
{
    public static string ExportMailingList(List<Customer> customers)
    {
        // Rows are about 95 characters. Reserving room up front means the builder
        // doesn't have to keep allocating new chunks as it grows.
        var sb = new StringBuilder(64 + customers.Count * 100);
        sb.Append("CustomerNumber,Name,Email,Street,City,Country\n");

        foreach (var c in customers)
        {
            // Each piece goes straight into the builder's buffer: no temporary row string.
            sb.Append(c.CustomerNumber).Append(',')
              .Append(c.Name).Append(',')
              .Append(c.Email).Append(',')
              .Append(c.Street).Append(',')
              .Append(c.City).Append(',')
              .Append(c.Country).Append('\n');
        }

        return sb.ToString();
    }
}
