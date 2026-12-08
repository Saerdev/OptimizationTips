function simulate(scenario) {
  const stats = { aliveSamples: [], spawned: 0, peakAlive: 0, checksum: 0 };

  // The pool: one typed array per field ("struct of arrays"), allocated once. Slots
  // 0..count-1 hold the live particles, packed together with no gaps. Float64Array keeps
  // the same double precision as plain JS numbers, so the results match the other levels.
  const capacity = scenario.maxParticles;
  const x = new Float64Array(capacity);
  const y = new Float64Array(capacity);
  const vx = new Float64Array(capacity);
  const vy = new Float64Array(capacity);
  const life = new Int32Array(capacity);
  let count = 0;

  for (let frame = 0; frame < FRAMES; frame++) {
    // Emit: fill the next free slots. No objects are created.
    const spawns = scenario.spawnsByFrame[frame];
    if (count + spawns.length > capacity) throw new Error("Particle pool is full.");
    for (let s = 0; s < spawns.length; s++) {
      const spawn = spawns[s];
      x[count] = spawn.x;
      y[count] = spawn.y;
      vx[count] = spawn.vx;
      vy[count] = spawn.vy;
      life[count] = spawn.life;
      count++;
    }
    stats.spawned += spawns.length;

    // Move, age and remove in a single pass. A dead particle's slot is filled with the last
    // live particle (swap-remove), so nothing shifts. Order changes, which is fine: nothing
    // here depends on it. Don't advance i: the moved particle still needs its update.
    let i = 0;
    while (i < count) {
      let velocityX = vx[i];
      let velocityY = vy[i] + GRAVITY * DT;
      velocityX *= DRAG;
      velocityY *= DRAG;
      const positionX = x[i] + velocityX * DT;
      let positionY = y[i] + velocityY * DT;
      if (positionY > GROUND) {
        positionY = GROUND;
        velocityY = -velocityY * BOUNCE;
      }

      const lifeLeft = life[i] - 1;
      if (lifeLeft > 0) {
        x[i] = positionX;
        y[i] = positionY;
        vx[i] = velocityX;
        vy[i] = velocityY;
        life[i] = lifeLeft;
        i++;
      } else {
        count--;
        x[i] = x[count];
        y[i] = y[count];
        vx[i] = vx[count];
        vy[i] = vy[count];
        life[i] = life[count];
      }
    }

    stats.peakAlive = Math.max(stats.peakAlive, count);
    if (frame % SAMPLE_EVERY === SAMPLE_EVERY - 1) {
      stats.aliveSamples.push(count);
      let checksum = 0; // a plain sum of whole numbers, so the changed order doesn't matter
      for (let j = 0; j < count; j++) checksum += Math.round(x[j]) + 7 * Math.round(y[j]);
      stats.checksum += checksum;
    }
  }

  return stats;
}
