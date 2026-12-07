function trackCutoffs(scores) {
  const all = [];
  const cutoffs = [];

  for (const score of scores) {
    all.push(score);

    // Re-rank the whole leaderboard so the top 10 are at the front...
    all.sort((a, b) => b.points - a.points);

    // ...then read the 10th place (or the last place while there are fewer than 10).
    cutoffs.push(all[Math.min(10, all.length) - 1].points);
  }

  return cutoffs;
}
