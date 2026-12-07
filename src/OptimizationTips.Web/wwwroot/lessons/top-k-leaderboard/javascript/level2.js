function trackCutoffs(scores) {
  // Always sorted ascending, so a new score only has to be put in its place.
  // We only need the points to answer the question, so that's all we store.
  const sorted = [];
  const cutoffs = [];

  for (const score of scores) {
    const points = score.points;

    // Binary search for the first position holding a bigger value.
    let lo = 0;
    let hi = sorted.length;
    while (lo < hi) {
      const mid = (lo + hi) >>> 1;
      if (sorted[mid] <= points) lo = mid + 1;
      else hi = mid;
    }

    // Insert without removing anything: shifts everything after `lo` one slot right.
    sorted.splice(lo, 0, points);

    // Ascending order: the 10th best is 10 from the end (or the lowest, if fewer than 10).
    cutoffs.push(sorted[Math.max(0, sorted.length - 10)]);
  }

  return cutoffs;
}
