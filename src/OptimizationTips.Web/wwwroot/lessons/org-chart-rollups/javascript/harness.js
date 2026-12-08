// The harness builds the test data and calls your solution. It's identical for every level,
// so the timings compare like with like. setup() is not timed; execute() is.

// Small seeded PRNG (mulberry32) so every run gets the same data.
function createRandom(seed) {
  return function nextInt(min, maxExclusive) {
    seed = (seed + 0x6d2b79f5) | 0;
    let t = Math.imul(seed ^ (seed >>> 15), 1 | seed);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    const r = ((t ^ (t >>> 14)) >>> 0) / 4294967296;
    return min + Math.floor(r * (maxExclusive - min));
  };
}

// size = number of employees. About one in four people manages a team of 3 to 10.
// At 1,500 employees the average person has about 6 or 7 managers above them.
// Each employee: { id, managerId (null for the CEO), name, salary (whole dollars per year) }.
function setup(size) {
  const nextInt = createRandom(42);

  // Build the tree top-down: position 0 is the CEO, and each manager's reports are
  // added behind everyone already waiting in the queue.
  const managerOf = new Array(size).fill(-1);
  const waiting = [0];
  let waitingHead = 0;
  let next = 1;
  while (next < size) {
    const position = waiting[waitingHead++];
    const isManager = position === 0 || waitingHead === waiting.length || nextInt(0, 4) === 0;
    if (!isManager) continue;

    const teamSize = nextInt(3, 11);
    for (let i = 0; i < teamSize && next < size; i++) {
      managerOf[next] = position;
      waiting.push(next);
      next++;
    }
  }

  // Real employee IDs don't follow the org chart: shuffle them, so a manager's ID
  // can be higher or lower than their reports'.
  const ids = new Array(size);
  for (let i = 0; i < size; i++) ids[i] = i + 1;
  for (let i = size - 1; i > 0; i--) {
    const j = nextInt(0, i + 1);
    [ids[i], ids[j]] = [ids[j], ids[i]];
  }

  // The list comes back from the database ordered by id.
  const byId = new Array(size + 1);
  for (let position = 0; position < size; position++) {
    const id = ids[position];
    byId[id] = {
      id,
      managerId: managerOf[position] < 0 ? null : ids[managerOf[position]],
      name: `Employee #${id}`,
      salary: nextInt(45_000, 250_000),
    };
  }
  return byId.slice(1);
}

// One rollup per employee, in list order: { employeeId, headcount, totalSalary } for
// everyone below them in the org chart (not counting themselves).
function execute(employees) {
  return getRollups(employees);
}

function describe(rollups) {
  let managers = 0;
  let top = 0;
  let reportingLines = 0;
  let checksum = 0;
  for (let i = 0; i < rollups.length; i++) {
    const r = rollups[i];
    if (r.headcount > 0) managers++;
    if (r.headcount > rollups[top].headcount) top = i;
    reportingLines += r.headcount; // = sum of everyone's depth below the CEO
    checksum += r.totalSalary * ((i % 7) + 1) + r.headcount;
  }
  return `${rollups.length} employees, ${managers} managers, ` +
    `CEO #${rollups[top].employeeId}: ${rollups[top].headcount} people, $${rollups[top].totalSalary} payroll, ` +
    `reporting lines ${reportingLines}, checksum ${checksum}`;
}
