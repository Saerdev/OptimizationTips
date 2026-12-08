function findHits(bullets, enemies, hits) {
  for (let b = 0; b < bullets.length; b++) {
    // Read the bullet once, into locals.
    const { x: bx, y: by, radius: br } = bullets[b];

    for (let e = 0; e < enemies.length; e++) {
      const enemy = enemies[e];
      const reach = br + enemy.radius;

      // Cheapest test first: most enemies are too far away on x alone.
      const dx = enemy.x - bx;
      if (dx >= reach || dx <= -reach) continue;
      const dy = enemy.y - by;
      if (dy >= reach || dy <= -reach) continue;

      // Compare squared distances: d < r  <=>  d² < r² (both are positive). No square root.
      if (dx * dx + dy * dy < reach * reach) hits.push({ bullet: b, enemy: e });
    }
  }
}
