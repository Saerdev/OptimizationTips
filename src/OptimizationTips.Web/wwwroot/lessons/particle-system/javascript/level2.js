function simulate(scenario) {
  const stats = { aliveSamples: [], spawned: 0, peakAlive: 0, checksum: 0 };
  const particles = [];

  for (let frame = 0; frame < FRAMES; frame++) {
    for (const s of scenario.spawnsByFrame[frame]) {
      particles.push({ position: { x: s.x, y: s.y }, velocity: { x: s.vx, y: s.vy }, life: s.life });
      stats.spawned++;
    }

    // Update each particle's own vectors instead of replacing them, and compact as we go:
    // `write` is where the next survivor belongs. One array for the whole run.
    let write = 0;
    for (let read = 0; read < particles.length; read++) {
      const p = particles[read];
      const velocity = p.velocity;
      const position = p.position;
      velocity.y += GRAVITY * DT;
      velocity.x *= DRAG;
      velocity.y *= DRAG;
      position.x += velocity.x * DT;
      position.y += velocity.y * DT;
      if (position.y > GROUND) {
        position.y = GROUND;
        velocity.y = -velocity.y * BOUNCE;
      }
      p.life--;
      if (p.life > 0) particles[write++] = p;
    }
    particles.length = write;

    stats.peakAlive = Math.max(stats.peakAlive, particles.length);
    if (frame % SAMPLE_EVERY === SAMPLE_EVERY - 1) {
      stats.aliveSamples.push(particles.length);
      let checksum = 0;
      for (const p of particles) checksum += Math.round(p.position.x) + 7 * Math.round(p.position.y);
      stats.checksum += checksum;
    }
  }

  return stats;
}
