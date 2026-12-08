function simulate(map) {
  const { width, height } = map;
  const count = map.units.length;

  const seenBy = new Int16Array(width * height);
  const explored = new Uint8Array(width * height);

  let visible = 0;
  let checksum = 0;
  let newlyExplored = 0;

  // A circle is one run of tiles per row. For each radius, store how far each row
  // reaches left and right of the centre: halfWidths[dy + r].
  const circles = new Map();
  const xs = new Int32Array(count);
  const ys = new Int32Array(count);
  const sight = new Array(count);
  for (let i = 0; i < count; i++) {
    const unit = map.units[i];
    xs[i] = unit.x;
    ys[i] = unit.y;
    if (!circles.has(unit.sight)) circles.set(unit.sight, halfWidthsFor(unit.sight));
    sight[i] = circles.get(unit.sight);
  }

  function show(x, y, halfWidths) {
    const r = (halfWidths.length - 1) >> 1;
    // Clip the rows and each row's run to the map once, so the inner loop has no edge checks.
    const lastRow = Math.min(y + r, height - 1);
    for (let ty = Math.max(y - r, 0); ty <= lastRow; ty++) {
      const half = halfWidths[ty - y + r];
      const row = ty * width;
      const end = row + Math.min(x + half, width - 1);
      for (let tile = row + Math.max(x - half, 0); tile <= end; tile++) {
        if (seenBy[tile]++ !== 0) continue;
        visible++;
        checksum += tile;
        if (explored[tile] === 0) {
          explored[tile] = 1;
          newlyExplored++;
        }
      }
    }
  }

  function hide(x, y, halfWidths) {
    const r = (halfWidths.length - 1) >> 1;
    const lastRow = Math.min(y + r, height - 1);
    for (let ty = Math.max(y - r, 0); ty <= lastRow; ty++) {
      const half = halfWidths[ty - y + r];
      const row = ty * width;
      const end = row + Math.min(x + half, width - 1);
      for (let tile = row + Math.max(x - half, 0); tile <= end; tile++) {
        if (--seenBy[tile] !== 0) continue;
        visible--;
        checksum -= tile;
      }
    }
  }

  const stats = [];
  for (let t = 0; t < map.ticks.length; t++) {
    newlyExplored = 0;

    if (t === 0) {
      for (let i = 0; i < count; i++) show(xs[i], ys[i], sight[i]);
    }

    for (const move of map.ticks[t]) {
      const i = move.unit;
      hide(xs[i], ys[i], sight[i]);
      xs[i] = move.x;
      ys[i] = move.y;
      show(xs[i], ys[i], sight[i]);
    }

    stats.push({ visible, newlyExplored, checksum });
  }

  return stats;
}

// For each row dy = -r..r, the largest dx with dx² + dy² <= r².
function halfWidthsFor(r) {
  const halfWidths = new Int32Array(2 * r + 1);
  for (let dy = -r; dy <= r; dy++) {
    let dx = 0;
    while ((dx + 1) * (dx + 1) + dy * dy <= r * r) dx++;
    halfWidths[dy + r] = dx;
  }
  return halfWidths;
}
