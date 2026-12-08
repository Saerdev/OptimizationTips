public static class Solution
{
    public static List<Rollup> GetRollups(List<Employee> employees)
    {
        var reportsOf = employees.ToLookup(e => e.ManagerId);

        // Remember every team total the first time it's computed.
        var teamTotals = new Dictionary<int, (int Headcount, long Salary)>(employees.Count);

        var result = new List<Rollup>(employees.Count);
        foreach (var employee in employees)
        {
            var (headcount, salary) = SumTeam(reportsOf, teamTotals, employee.Id);
            result.Add(new Rollup(employee.Id, headcount, salary));
        }
        return result;
    }

    static (int Headcount, long Salary) SumTeam(
        ILookup<int?, Employee> reportsOf,
        Dictionary<int, (int Headcount, long Salary)> teamTotals,
        int managerId)
    {
        // Already done this team (as part of some ancestor's total)? Reuse it.
        if (teamTotals.TryGetValue(managerId, out var known))
            return known;

        int headcount = 0;
        long salary = 0;
        foreach (var report in reportsOf[managerId])
        {
            var below = SumTeam(reportsOf, teamTotals, report.Id);
            headcount += 1 + below.Headcount;
            salary += report.Salary + below.Salary;
        }

        teamTotals[managerId] = (headcount, salary);
        return (headcount, salary);
    }
}
