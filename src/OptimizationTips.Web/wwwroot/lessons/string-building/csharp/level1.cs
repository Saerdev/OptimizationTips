public static class Solution
{
    public static string ExportMailingList(List<Customer> customers)
    {
        string csv = "CustomerNumber,Name,Email,Street,City,Country\n";

        foreach (var c in customers)
        {
            // Strings are immutable: this builds a brand-new string and copies
            // everything written so far into it, then adds the new row.
            csv += c.CustomerNumber + "," + c.Name + "," + c.Email + "," +
                   c.Street + "," + c.City + "," + c.Country + "\n";
        }

        return csv;
    }
}
