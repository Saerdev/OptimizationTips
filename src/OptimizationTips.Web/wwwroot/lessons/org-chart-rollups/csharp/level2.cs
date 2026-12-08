public static class Solution
{
    public static List<Rollup> GetRollups(List<Employee> employees)
    {
        // One pass: file every employee under their manager's ID.
        var reportsOf = employees.ToLookup(e => e.ManagerId);

        var result = new List<Rollup>(employees.Count);
        foreach (var employee in employees)
        {
            var (headcount, salary) = SumTeam(reportsOf, employee.Id);
            result.Add(new Rollup(employee.Id, headcount, salary));
        }
        return result;
    }

    static (int Headcount, long Salary) SumTeam(ILookup<int?, Employee> reportsOf, int managerId)
    {
        int headcount = 0;
        long salary = 0;

        // A hash lookup instead of a scan. Missing key = no reports = empty sequence.
        foreach (var report in reportsOf[managerId])
        {
            var below = SumTeam(reportsOf, report.Id);
            headcount += 1 + below.Headcount;
            salary += report.Salary + below.Salary;
        }

        return (headcount, salary);
    }
}
