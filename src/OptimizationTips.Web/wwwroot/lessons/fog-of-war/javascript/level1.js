function simulate(map) {
  const units = map.units.map(u => ({ ...u })); // our own copy: we move units around
  const explored = Array.from({ length: map.height }, () => new Array(map.width).fill(false));
  const stats = [];

  for (const moves of map.ticks) {
    for (const move of moves) {
      units[move.unit].x = move.x;
      units[move.unit].y = move.y;
    }

    const visible = computeVisibility(map, units);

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

// A tile is visible if it's within sight of some unit.
function computeVisibility(map, units) {
  const visible = Array.from({ length: map.height }, () => new Array(map.width).fill(false));
  for (let y = 0; y < map.height; y++) {
    for (let x = 0; x < map.width; x++) {
      visible[y][x] = units.some(u => distance(u.x, u.y, x, y) <= u.sight);
    }
  }
  return visible;
}

function distance(x1, y1, x2, y2) {
  const dx = x2 - x1;
  const dy = y2 - y1;
  return Math.sqrt(dx * dx + dy * dy);
}
