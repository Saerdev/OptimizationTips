// Buffers are allocated once and reused every frame (a game does no allocation per frame).
let cellStart = new Int32Array(0);
let cellOf = new Int32Array(0), ids = new Int32Array(0);
let xs = new Float64Array(0), ys = new Float64Array(0), radii = new Float64Array(0);

function findHits(bullets, enemies, hits) {
  // A cell is as wide as the biggest possible reach (largest bullet + largest enemy radius), so a
  // bullet can only touch enemies whose center is in its own cell or one of the 8 around it.
  const cellSize = MAX_BULLET_RADIUS + MAX_ENEMY_RADIUS; // 36 px
  const columns = Math.floor(WIDTH / cellSize) + 1;
  const rows = Math.floor(HEIGHT / cellSize) + 1;

  const n = enemies.length;
  if (cellStart.length !== columns * rows + 1) cellStart = new Int32Array(columns * rows + 1);
  if (ids.length !== n) {
    cellOf = new Int32Array(n); ids = new Int32Array(n);
    xs = new Float64Array(n); ys = new Float64Array(n); radii = new Float64Array(n);
  }

  // ---- Build: counting sort of the enemies by cell, into flat typed arrays. ----
  cellStart.fill(0);
  for (let e = 0; e < n; e++) {
    const cell = Math.floor(enemies[e].y / cellSize) * columns + Math.floor(enemies[e].x / cellSize);
    cellOf[e] = cell;
    cellStart[cell]++;
  }
  // Running totals: cellStart[c] is now where cell c *ends*...
  for (let c = 1; c < cellStart.length; c++) cellStart[c] += cellStart[c - 1];
  // ...and filling each cell from the back leaves it pointing at where cell c starts.
  for (let e = n - 1; e >= 0; e--) {
    const slot = --cellStart[cellOf[e]];
    ids[slot] = e;
    xs[slot] = enemies[e].x;
    ys[slot] = enemies[e].y;
    radii[slot] = enemies[e].radius;
  }

  // ---- Query: each bullet looks at the 3 × 3 cells around its own. ----
  for (let b = 0; b < bullets.length; b++) {
    const { x: bx, y: by, radius: br } = bullets[b];
    const col = Math.floor(bx / cellSize), row = Math.floor(by / cellSize);
    const colFrom = Math.max(col - 1, 0), colTo = Math.min(col + 1, columns - 1);
    const rowTo = Math.min(row + 1, rows - 1);

    for (let r = Math.max(row - 1, 0); r <= rowTo; r++) {
      // Three cells side by side in a row are stored next to each other: one range.
      const end = cellStart[r * columns + colTo + 1];
      for (let k = cellStart[r * columns + colFrom]; k < end; k++) {
        const reach = br + radii[k];
        const dx = xs[k] - bx, dy = ys[k] - by;
        if (dx * dx + dy * dy < reach * reach) hits.push({ bullet: b, enemy: ids[k] });
      }
    }
  }
}
