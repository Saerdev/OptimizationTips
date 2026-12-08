function suggest(terms, queries) {
  // Two rows of the table, allocated once and reused for every pair.
  let longest = 0;
  for (let t = 0; t < terms.length; t++) {
    if (terms[t].length > longest) longest = terms[t].length;
  }
  const rows = [new Int32Array(longest + 1), new Int32Array(longest + 1)];

  const result = new Array(queries.length);
  for (let q = 0; q < queries.length; q++) {
    const query = queries[q];
    let bestTerm = null;
    let bestDistance = Infinity;
    for (let t = 0; t < terms.length; t++) {
      const term = terms[t];
      // Every edit changes the length by at most 1, so this term can't be close enough.
      if (Math.abs(term.length - query.length) > MAX_DISTANCE) continue;

      const distance = levenshtein(query, term, rows);
      if (distance > MAX_DISTANCE) continue;

      if (distance < bestDistance || (distance === bestDistance && term < bestTerm)) {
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

// Same table as level 1, but each row only needs the row above it.
function levenshtein(a, b, rows) {
  let previous = rows[0];
  let current = rows[1];
  for (let j = 0; j <= b.length; j++) previous[j] = j;

  for (let i = 1; i <= a.length; i++) {
    current[0] = i;
    const letter = a.charCodeAt(i - 1);
    for (let j = 1; j <= b.length; j++) {
      const cost = letter === b.charCodeAt(j - 1) ? 0 : 1;
      current[j] = Math.min(previous[j] + 1, current[j - 1] + 1, previous[j - 1] + cost);
    }
    const swap = previous;
    previous = current;
    current = swap;
  }
  return previous[b.length]; // after the last swap, "previous" holds the final row
}
