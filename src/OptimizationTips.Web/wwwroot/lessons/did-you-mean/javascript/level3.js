function suggest(terms, queries) {
  let longest = 0;
  for (let t = 0; t < terms.length; t++) {
    if (terms[t].length > longest) longest = terms[t].length;
  }
  const rows = [new Int32Array(longest + 2), new Int32Array(longest + 2)];

  const result = new Array(queries.length);
  for (let q = 0; q < queries.length; q++) {
    const query = queries[q];
    let bestTerm = null;
    let bestDistance = MAX_DISTANCE;
    for (let t = 0; t < terms.length; t++) {
      const term = terms[t];
      // Only a term at least as close as the best so far can still win,
      // so the cut-off shrinks as soon as we find something good.
      const limit = bestDistance;
      if (Math.abs(term.length - query.length) > limit) continue;

      const distance = boundedLevenshtein(query, term, limit, rows);
      if (distance > limit) continue;

      if (bestTerm === null || distance < bestDistance || term < bestTerm) {
        bestTerm = term;
        bestDistance = distance;
      }
    }

    result[q] = bestTerm === null
      ? { query, term: null, distance: -1 }
      : { query, term: bestTerm, distance: bestDistance };
  }
  return result;
}

// The edit distance if it's at most limit, otherwise limit + 1 ("too far").
// Only the cells within limit of the diagonal can be <= limit, so those are all we fill in.
function boundedLevenshtein(a, b, limit, rows) {
  let previous = rows[0];
  let current = rows[1];
  const tooFar = limit + 1;

  // Row 0, inside the band. The cell just past the band counts as "too far".
  const last = Math.min(b.length, limit);
  for (let j = 0; j <= last; j++) previous[j] = j;
  previous[last + 1] = tooFar;

  for (let i = 1; i <= a.length; i++) {
    const from = Math.max(1, i - limit);
    const to = Math.min(b.length, i + limit);

    // The cell left of the band: the real value in column 0, otherwise "too far".
    current[from - 1] = from === 1 ? i : tooFar;
    let rowBest = current[from - 1];

    const letter = a.charCodeAt(i - 1);
    for (let j = from; j <= to; j++) {
      const cost = letter === b.charCodeAt(j - 1) ? 0 : 1;
      const value = Math.min(previous[j] + 1, current[j - 1] + 1, previous[j - 1] + cost);
      current[j] = value;
      if (value < rowBest) rowBest = value;
    }
    current[to + 1] = tooFar;

    // Distances never go down along a path through the table. If every cell
    // in this row is already over the limit, the final answer is too: stop.
    if (rowBest > limit) return tooFar;

    const swap = previous;
    previous = current;
    current = swap;
  }
  return Math.min(previous[b.length], tooFar);
}
