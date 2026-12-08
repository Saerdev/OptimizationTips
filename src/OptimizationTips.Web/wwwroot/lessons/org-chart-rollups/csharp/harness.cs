// The harness builds the test data and calls your Solution. It's identical for every level,
// so the timings compare like with like. Setup is not timed; Execute is.

public sealed class Employee
{
    public int Id { get; init; }
    public int? ManagerId { get; init; } // null for the CEO
    public string Name { get; init; } = "";
    public int Salary { get; init; }      // whole dollars per year
}

// Everyone below an employee in the org chart, directly or indirectly (not counting themselves).
public sealed record Rollup(int EmployeeId, int Headcount, long TotalSalary);

public static class Harness
{
    // size = number of employees. About one in four people manages a team of 3 to 10.
    // At 1,500 employees the average person has about 6.5 managers above them.
    public static List<Employee> Setup(int size)
    {
        var random = new Random(42);

        // Build the tree top-down: position 0 is the CEO, and each manager's reports are
        // added behind everyone already waiting in the queue.
        var managerOf = new int[size];
        managerOf[0] = -1;
        var waiting = new Queue<int>();
        waiting.Enqueue(0);
        int next = 1;
        while (next < size)
        {
            int position = waiting.Dequeue();
            bool isManager = position == 0 || waiting.Count == 0 || random.Next(4) == 0;
            if (!isManager) continue;

            int teamSize = random.Next(3, 11);
            for (int i = 0; i < teamSize && next < size; i++)
            {
                managerOf[next] = position;
                waiting.Enqueue(next);
                next++;
            }
        }

        // Real employee IDs don't follow the org chart: shuffle them, so a manager's ID
        // can be higher or lower than their reports'.
        var ids = new int[size];
        for (int i = 0; i < size; i++) ids[i] = i + 1;
        for (int i = size - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            (ids[i], ids[j]) = (ids[j], ids[i]);
        }

        // The list comes back from the database ordered by Id.
        var byId = new Employee[size + 1];
        for (int position = 0; position < size; position++)
        {
            int id = ids[position];
            byId[id] = new Employee
            {
                Id = id,
                ManagerId = managerOf[position] < 0 ? null : ids[managerOf[position]],
                Name = $"Employee #{id}",
                Salary = random.Next(45_000, 250_000),
            };
        }
        return byId.Skip(1).ToList();
    }

    public static List<Rollup> Execute(List<Employee> employees) =>
        Solution.GetRollups(employees);

    public static string Describe(List<Rollup> rollups)
    {
        int managers = 0, top = 0;
        long reportingLines = 0, checksum = 0;
        for (int i = 0; i < rollups.Count; i++)
        {
            var r = rollups[i];
            if (r.Headcount > 0) managers++;
            if (r.Headcount > rollups[top].Headcount) top = i;
            reportingLines += r.Headcount; // = sum of everyone's depth below the CEO
            checksum += r.TotalSalary * (i % 7 + 1) + r.Headcount;
        }
        return $"{rollups.Count} employees, {managers} managers, " +
               $"CEO #{rollups[top].EmployeeId}: {rollups[top].Headcount} people, ${rollups[top].TotalSalary} payroll, " +
               $"reporting lines {reportingLines}, checksum {checksum}";
    }
}
