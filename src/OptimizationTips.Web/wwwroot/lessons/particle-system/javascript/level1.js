// Tiny 2D vector helpers: each one returns a new { x, y } object.
function vec(x, y) {
  return { x, y };
}
function add(a, b) {
  return vec(a.x + b.x, a.y + b.y);
}
function scale(v, s) {
  return vec(v.x * s, v.y * s);
}

function simulate(scenario) {
  const stats = { aliveSamples: [], spawned: 0, peakAlive: 0, checksum: 0 };
  const particles = [];

  for (let frame = 0; frame < FRAMES; frame++) {
    // Emit: a new particle object (and two vectors) for every spark.
    for (const s of scenario.spawnsByFrame[frame]) {
      particles.push({ position: vec(s.x, s.y), velocity: vec(s.vx, s.vy), life: s.life });
      stats.spawned++;
    }

    // Move and age every particle.
    for (const p of particles) {
      p.velocity = scale(add(p.velocity, vec(0, GRAVITY * DT)), DRAG);
      p.position = add(p.position, scale(p.velocity, DT));
      if (p.position.y > GROUND) {
        p.position = vec(p.position.x, GROUND);
        p.velocity = vec(p.velocity.x, -p.velocity.y * BOUNCE);
      }
      p.life--;
    }

    // Clean up the dead ones. Splicing the array you're looping over skips elements,
    // so loop over a copy.
    for (const p of [...particles]) {
      if (p.life <= 0) particles.splice(particles.indexOf(p), 1);
    }

    stats.peakAlive = Math.max(stats.peakAlive, particles.length);
    if (frame % SAMPLE_EVERY === SAMPLE_EVERY - 1) {
      stats.aliveSamples.push(particles.length);
      stats.checksum += particles.reduce(
        (sum, p) => sum + Math.round(p.position.x) + 7 * Math.round(p.position.y), 0);
    }
  }

  return stats;
}
