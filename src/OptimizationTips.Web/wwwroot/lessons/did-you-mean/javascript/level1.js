function suggest(terms, queries) {
  return queries.map(query => {
    // Score every term, keep the close ones, and take the best (ties: alphabetical).
    const matches = terms
      .map(term => ({ term, distance: levenshtein(query, term) }))
      .filter(match => match.distance <= MAX_DISTANCE)
      .sort((x, y) => x.distance - y.distance || (x.term < y.term ? -1 : x.term > y.term ? 1 : 0));

    const best = matches[0];
    return best === undefined
      ? { query, term: null, distance: -1 }
      : { query, term: best.term, distance: best.distance };
  });
}

// The textbook algorithm: d[i][j] = the fewest edits that turn
// the first i letters of a into the first j letters of b.
function levenshtein(a, b) {
  const d = [];
  for (let i = 0; i <= a.length; i++) {
    d.push(new Array(b.length + 1).fill(0));
    d[i][0] = i; // delete all i letters
  }
  for (let j = 0; j <= b.length; j++) d[0][j] = j; // insert all j letters

  for (let i = 1; i <= a.length; i++) {
    for (let j = 1; j <= b.length; j++) {
      const cost = a[i - 1] === b[j - 1] ? 0 : 1;
      d[i][j] = Math.min(
        d[i - 1][j] + 1,        // delete a letter
        d[i][j - 1] + 1,        // insert a letter
        d[i - 1][j - 1] + cost, // keep or replace a letter
      );
    }
  }
  return d[a.length][b.length];
}
