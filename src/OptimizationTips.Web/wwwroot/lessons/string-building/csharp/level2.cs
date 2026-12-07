public static class Solution
{
    public static string ExportMailingList(List<Customer> customers)
    {
        // A StringBuilder appends into a growable buffer instead of copying the whole text each time.
        var sb = new StringBuilder();
        sb.Append("CustomerNumber,Name,Email,Street,City,Country\n");

        foreach (var c in customers)
        {
            // Still builds a temporary row string first, then copies it into the builder.
            sb.Append(c.CustomerNumber + "," + c.Name + "," + c.Email + "," +
                      c.Street + "," + c.City + "," + c.Country + "\n");
        }

        return sb.ToString();
    }
}
