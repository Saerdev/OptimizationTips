function getRollups(employees) {
  // Employee ids are small and dense (1, 2, 3, ...), so they can index typed arrays directly.
  let maxId = 0;
  for (let i = 0; i < employees.length; i++) {
    if (employees[i].id > maxId) maxId = employees[i].id;
  }

  const managerOf = new Int32Array(maxId + 1);   // 0 = no manager
  const headcount = new Int32Array(maxId + 1);   // team size, *including* the person
  const salary = new Float64Array(maxId + 1);    // team payroll, including the person
  const openReports = new Int32Array(maxId + 1); // direct reports not yet added in

  for (let i = 0; i < employees.length; i++) {
    const employee = employees[i];
    const manager = employee.managerId ?? 0;
    managerOf[employee.id] = manager;
    headcount[employee.id] = 1;
    salary[employee.id] = employee.salary;
    if (manager !== 0) openReports[manager]++;
  }

  // Start with everyone who has no reports: their totals are already final.
  const ready = new Int32Array(employees.length);
  let head = 0;
  let tail = 0;
  for (let i = 0; i < employees.length; i++) {
    const id = employees[i].id;
    if (openReports[id] === 0) ready[tail++] = id;
  }

  // Hand each finished total up to the manager. When a manager's last report
  // has handed theirs in, the manager is finished too. No recursion, no Map lookups.
  while (head < tail) {
    const id = ready[head++];
    const manager = managerOf[id];
    if (manager === 0) continue; // the CEO

    headcount[manager] += headcount[id];
    salary[manager] += salary[id];
    if (--openReports[manager] === 0) ready[tail++] = manager;
  }

  // The report shows the people *below* someone, so take the person back out.
  const result = new Array(employees.length);
  for (let i = 0; i < employees.length; i++) {
    const employee = employees[i];
    result[i] = {
      employeeId: employee.id,
      headcount: headcount[employee.id] - 1,
      totalSalary: salary[employee.id] - employee.salary,
    };
  }
  return result;
}
