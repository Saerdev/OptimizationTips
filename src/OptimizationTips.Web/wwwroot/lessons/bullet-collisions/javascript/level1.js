function findHits(bullets, enemies, hits) {
  for (const bullet of bullets) {
    // Which enemies is this bullet touching? Two circles overlap when the distance
    // between their centers is less than the sum of their radii.
    const struck = enemies.filter((enemy) => distance(bullet, enemy) < bullet.radius + enemy.radius);

    for (const enemy of struck) {
      hits.push({ bullet: bullet.id, enemy: enemy.id });
    }
  }
}

function distance(a, b) {
  return Math.hypot(b.x - a.x, b.y - a.y);
}
