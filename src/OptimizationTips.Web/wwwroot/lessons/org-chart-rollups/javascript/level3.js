function getRollups(employees) {
  const reportsOf = Map.groupBy(employees, e => e.managerId);

  // Remember every team total the first time it's computed.
  const teamTotals = new Map();

  return employees.map(employee => {
    const team = sumTeam(reportsOf, teamTotals, employee.id);
    return { employeeId: employee.id, headcount: team.headcount, totalSalary: team.salary };
  });
}

function sumTeam(reportsOf, teamTotals, managerId) {
  // Already done this team (as part of some ancestor's total)? Reuse it.
  const known = teamTotals.get(managerId);
  if (known !== undefined) return known;

  let headcount = 0;
  let salary = 0;
  for (const report of reportsOf.get(managerId) ?? []) {
    const below = sumTeam(reportsOf, teamTotals, report.id);
    headcount += 1 + below.headcount;
    salary += report.salary + below.salary;
  }

  const team = { headcount, salary };
  teamTotals.set(managerId, team);
  return team;
}
