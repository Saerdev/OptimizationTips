public static class Solution
{
    public static List<Rollup> GetRollups(List<Employee> employees)
    {
        // Employee IDs are small and dense (1, 2, 3, ...), so they can index arrays directly.
        int maxId = 0;
        foreach (var employee in CollectionsMarshal.AsSpan(employees))
            maxId = Math.Max(maxId, employee.Id);

        var managerOf = new int[maxId + 1];      // 0 = no manager
        var headcount = new int[maxId + 1];      // team size, *including* the person
        var salary = new long[maxId + 1];        // team payroll, including the person
        var openReports = new int[maxId + 1];    // direct reports not yet added in

        foreach (var employee in CollectionsMarshal.AsSpan(employees))
        {
            managerOf[employee.Id] = employee.ManagerId ?? 0;
            headcount[employee.Id] = 1;
            salary[employee.Id] = employee.Salary;
            if (employee.ManagerId is int manager)
                openReports[manager]++;
        }

        // Start with everyone who has no reports: their totals are already final.
        var ready = new int[employees.Count];
        int head = 0, tail = 0;
        foreach (var employee in CollectionsMarshal.AsSpan(employees))
        {
            if (openReports[employee.Id] == 0)
                ready[tail++] = employee.Id;
        }

        // Hand each finished total up to the manager. When a manager's last report
        // has handed theirs in, the manager is finished too. No recursion, no lookups.
        while (head < tail)
        {
            int id = ready[head++];
            int manager = managerOf[id];
            if (manager == 0)
                continue; // the CEO

            headcount[manager] += headcount[id];
            salary[manager] += salary[id];
            if (--openReports[manager] == 0)
                ready[tail++] = manager;
        }

        var result = new List<Rollup>(employees.Count);
        foreach (var employee in CollectionsMarshal.AsSpan(employees))
        {
            // The report shows the people *below* someone, so take the person back out.
            result.Add(new Rollup(employee.Id, headcount[employee.Id] - 1, salary[employee.Id] - employee.Salary));
        }
        return result;
    }
}
