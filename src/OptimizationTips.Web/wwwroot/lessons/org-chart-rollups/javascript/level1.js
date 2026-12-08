function getRollups(employees) {
  return employees.map(employee => {
    const team = sumTeam(employees, employee.id);
    return { employeeId: employee.id, headcount: team.headcount, totalSalary: team.salary };
  });
}

// Everyone who reports to managerId, directly or through someone else.
function sumTeam(employees, managerId) {
  let headcount = 0;
  let salary = 0;

  // Find the direct reports...
  for (const report of employees.filter(e => e.managerId === managerId)) {
    // ...and add each one plus their whole team.
    const below = sumTeam(employees, report.id);
    headcount += 1 + below.headcount;
    salary += report.salary + below.salary;
  }

  return { headcount, salary };
}
