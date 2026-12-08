function getRollups(employees) {
  // One pass: file every employee under their manager's id.
  const reportsOf = Map.groupBy(employees, e => e.managerId);

  return employees.map(employee => {
    const team = sumTeam(reportsOf, employee.id);
    return { employeeId: employee.id, headcount: team.headcount, totalSalary: team.salary };
  });
}

function sumTeam(reportsOf, managerId) {
  let headcount = 0;
  let salary = 0;

  // A hash lookup instead of a scan. No entry = no reports.
  for (const report of reportsOf.get(managerId) ?? []) {
    const below = sumTeam(reportsOf, report.id);
    headcount += 1 + below.headcount;
    salary += report.salary + below.salary;
  }

  return { headcount, salary };
}
