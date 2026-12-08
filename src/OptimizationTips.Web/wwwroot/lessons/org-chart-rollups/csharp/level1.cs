public static class Solution
{
    public static List<Rollup> GetRollups(List<Employee> employees)
    {
        var result = new List<Rollup>(employees.Count);
        foreach (var employee in employees)
        {
            var (headcount, salary) = SumTeam(employees, employee.Id);
            result.Add(new Rollup(employee.Id, headcount, salary));
        }
        return result;
    }

    // Everyone who reports to managerId, directly or through someone else.
    static (int Headcount, long Salary) SumTeam(List<Employee> employees, int managerId)
    {
        int headcount = 0;
        long salary = 0;

        // Find the direct reports...
        foreach (var report in employees.Where(e => e.ManagerId == managerId))
        {
            // ...and add each one plus their whole team.
            var below = SumTeam(employees, report.Id);
            headcount += 1 + below.Headcount;
            salary += report.Salary + below.Salary;
        }

        return (headcount, salary);
    }
}
