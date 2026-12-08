function findHits(bullets, enemies, hits) {
  // Two circles can only overlap if their centers are less than this far apart on x.
  const maxReach = MAX_BULLET_RADIUS + MAX_ENEMY_RADIUS;

  // ---- Sort: both lists by x. ----
  const sortedBullets = [...bullets].sort((a, b) => a.x - b.x);
  const sortedEnemies = [...enemies].sort((a, b) => a.x - b.x);

  // ---- Sweep: walk the enemies left to right. The bullets that can touch an enemy form a
  // window in the sorted bullets, and that window only ever moves to the right. ----
  let first = 0;
  for (const enemy of sortedEnemies) {
    // Bullets this far left can't touch this enemy, nor any enemy after it.
    while (first < sortedBullets.length && sortedBullets[first].x <= enemy.x - maxReach) first++;

    for (let j = first; j < sortedBullets.length && sortedBullets[j].x < enemy.x + maxReach; j++) {
      const bullet = sortedBullets[j];
      const reach = bullet.radius + enemy.radius;
      const dx = enemy.x - bullet.x;
      const dy = enemy.y - bullet.y;
      if (dy >= reach || dy <= -reach) continue;
      if (dx * dx + dy * dy < reach * reach) hits.push({ bullet: bullet.id, enemy: enemy.id });
    }
  }
}
