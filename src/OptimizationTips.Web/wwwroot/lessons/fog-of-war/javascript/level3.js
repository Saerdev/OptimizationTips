function simulate(map) {
  const { width, height } = map;
  const count = map.units.length;

  // How many units can see each tile (y * width + x). Visible means "more than zero".
  const seenBy = new Int16Array(width * height);
  const explored = new Uint8Array(width * height);

  // Kept up to date as tiles flip between visible and hidden, so a tick never scans the map.
  let visible = 0;
  let checksum = 0;
  let newlyExplored = 0;

  // Every unit has the same circle shape for its sight radius: work each shape out once.
  const circles = new Map();
  const xs = new Int32Array(count);
  const ys = new Int32Array(count);
  const sight = new Array(count);
  for (let i = 0; i < count; i++) {
    const unit = map.units[i];
    xs[i] = unit.x;
    ys[i] = unit.y;
    if (!circles.has(unit.sight)) circles.set(unit.sight, circle(unit.sight));
    sight[i] = circles.get(unit.sight);
  }

  // offsets = [dx0, dy0, dx1, dy1, ...]; delta = +1 to show the circle, -1 to hide it.
  function stamp(x, y, offsets, delta) {
    for (let k = 0; k < offsets.length; k += 2) {
      const tx = x + offsets[k];
      const ty = y + offsets[k + 1];
      if (tx < 0 || tx >= width || ty < 0 || ty >= height) continue; // off the map

      const tile = ty * width + tx;
      const before = seenBy[tile];
      seenBy[tile] = before + delta;

      if (before === 0) { // hidden -> visible
        visible++;
        checksum += tile;
        if (explored[tile] === 0) {
          explored[tile] = 1;
          newlyExplored++;
        }
      } else if (before + delta === 0) { // visible -> hidden
        visible--;
        checksum -= tile;
      }
    }
  }

  const stats = [];
  for (let t = 0; t < map.ticks.length; t++) {
    newlyExplored = 0;

    if (t === 0) {
      // First tick: nothing is visible yet, so every unit stamps its circle.
      for (let i = 0; i < count; i++) stamp(xs[i], ys[i], sight[i], +1);
    }

    // After that, only the units that moved change anything: take their old circle
    // off the map and put the new one on. Everyone standing still is left alone.
    for (const move of map.ticks[t]) {
      const i = move.unit;
      stamp(xs[i], ys[i], sight[i], -1);
      xs[i] = move.x;
      ys[i] = move.y;
      stamp(xs[i], ys[i], sight[i], +1);
    }

    stats.push({ visible, newlyExplored, checksum });
  }

  return stats;
}

// Every (dx, dy) with dx² + dy² <= r²: the tiles a unit at (0, 0) can see.
function circle(r) {
  const offsets = [];
  for (let dy = -r; dy <= r; dy++) {
    for (let dx = -r; dx <= r; dx++) {
      if (dx * dx + dy * dy <= r * r) offsets.push(dx, dy);
    }
  }
  return Int32Array.from(offsets);
}
