function simulate(map) {
  const units = map.units.map(u => ({ ...u })); // our own copy: we move units around
  const visible = Array.from({ length: map.height }, () => new Array(map.width).fill(false));
  const explored = Array.from({ length: map.height }, () => new Array(map.width).fill(false));
  const stats = [];

  for (const moves of map.ticks) {
    for (const move of moves) {
      units[move.unit].x = move.x;
      units[move.unit].y = move.y;
    }

    computeVisibility(map, units, visible);

    let visibleCount = 0;
    let newlyExplored = 0;
    let checksum = 0;
    for (let y = 0; y < map.height; y++) {
      for (let x = 0; x < map.width; x++) {
        if (!visible[y][x]) continue;
        visibleCount++;
        checksum += y * map.width + x;
        if (!explored[y][x]) {
          explored[y][x] = true;
          newlyExplored++;
        }
      }
    }
    stats.push({ visible: visibleCount, newlyExplored, checksum });
  }

  return stats;
}

// Instead of asking every tile about every unit, let every unit mark the tiles it can see.
// A unit can only see tiles inside the square around it, so that's all we look at.
function computeVisibility(map, units, visible) {
  for (const row of visible) row.fill(false);
  for (const unit of units) {
    const r = unit.sight;
    const rSquared = r * r;
    const minX = Math.max(unit.x - r, 0), maxX = Math.min(unit.x + r, map.width - 1);
    const minY = Math.max(unit.y - r, 0), maxY = Math.min(unit.y + r, map.height - 1);

    for (let y = minY; y <= maxY; y++) {
      const dy = y - unit.y;
      const row = visible[y];
      for (let x = minX; x <= maxX; x++) {
        const dx = x - unit.x;
        if (dx * dx + dy * dy <= rSquared) { // same test as distance() <= sight, no square root
          row[x] = true;
        }
      }
    }
  }
}
