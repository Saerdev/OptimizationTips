function suggest(terms, queries) {
  // One pass to prepare the catalog: group the terms by length, and give each one a
  // 32-bit "which letters does it use" mask (bit c & 31 is set for every letter c).
  let longest = 0;
  for (let t = 0; t < terms.length; t++) {
    if (terms[t].length > longest) longest = terms[t].length;
  }

  const start = new Int32Array(longest + 2); // terms of length n are byLength[start[n]..start[n + 1])
  for (let t = 0; t < terms.length; t++) start[terms[t].length + 1]++;
  for (let n = 1; n <= longest + 1; n++) start[n] += start[n - 1];

  const byLength = new Array(terms.length);
  const masks = new Int32Array(terms.length);
  const next = start.slice();
  for (let t = 0; t < terms.length; t++) {
    const term = terms[t];
    const at = next[term.length]++;
    byLength[at] = term;
    masks[at] = letterMask(term);
  }

  const rows = [new Int32Array(longest + 2), new Int32Array(longest + 2)];

  const result = new Array(queries.length);
  for (let q = 0; q < queries.length; q++) {
    const query = queries[q];
    const queryMask = letterMask(query);
    let bestTerm = null;
    let bestDistance = MAX_DISTANCE;

    // Same length first (where most typos land), then 1 longer/shorter, then 2.
    // A good match found early shrinks the limit, and the outer lengths get skipped.
    for (let offset = 0; offset <= bestDistance; offset++) {
      for (let side = 0; side < (offset === 0 ? 1 : 2); side++) {
        const length = side === 0 ? query.length + offset : query.length - offset;
        if (length < 1 || length > longest) continue;

        for (let t = start[length]; t < start[length + 1]; t++) {
          const limit = bestDistance;
          if (offset > limit) break;

          // Each edit adds or removes at most one letter from the set of letters
          // used, so a term using many different letters can't be close.
          if (popCount(masks[t] ^ queryMask) > 2 * limit) continue;

          const term = byLength[t];
          const distance = boundedLevenshtein(query, term, limit, rows);
          if (distance > limit) continue;

          if (bestTerm === null || distance < bestDistance || term < bestTerm) {
            bestTerm = term;
            bestDistance = distance;
          }
        }
      }
    }

    result[q] = bestTerm === null
      ? { query, term: null, distance: -1 }
      : { query, term: bestTerm, distance: bestDistance };
  }
  return result;
}

function letterMask(word) {
  let mask = 0;
  for (let i = 0; i < word.length; i++) mask |= 1 << (word.charCodeAt(i) & 31);
  return mask;
}

// Counts the 1 bits in a 32-bit number (JavaScript has no built-in for this).
function popCount(x) {
  x = x - ((x >>> 1) & 0x55555555);
  x = (x & 0x33333333) + ((x >>> 2) & 0x33333333);
  return Math.imul((x + (x >>> 4)) & 0x0f0f0f0f, 0x01010101) >>> 24;
}

// Level 3's banded table with the early exit, unchanged.
function boundedLevenshtein(a, b, limit, rows) {
  let previous = rows[0];
  let current = rows[1];
  const tooFar = limit + 1;

  const last = Math.min(b.length, limit);
  for (let j = 0; j <= last; j++) previous[j] = j;
  previous[last + 1] = tooFar;

  for (let i = 1; i <= a.length; i++) {
    const from = Math.max(1, i - limit);
    const to = Math.min(b.length, i + limit);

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

    if (rowBest > limit) return tooFar;

    const swap = previous;
    previous = current;
    current = swap;
  }
  return Math.min(previous[b.length], tooFar);
}
