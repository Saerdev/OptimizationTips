// The harness builds the test data and calls your solution. It's identical for every level,
// so the timings compare like with like. setup() is not timed; execute() is.

// Only suggest a term that is at most this many single-letter edits away from the query.
const MAX_DISTANCE = 2;

const QUERY_COUNT = 100;
const TYPO_COUNT = 90; // the other 10 are made-up words, which usually match nothing

const ONSETS = ["b", "c", "d", "f", "g", "h", "k", "l", "m", "n", "p", "r", "s", "t", "v", "w", "z", "br", "ch", "cl", "cr", "dr", "fl", "gr", "pl", "pr", "sh", "sl", "st", "tr"];
const VOWELS = ["a", "e", "i", "o", "u", "a", "e", "o", "ai", "ea", "ee", "io", "oo", "ou"];
const CODAS = ["", "", "", "n", "r", "s", "t", "l", "m", "x", "ck", "nd", "st"];

// Small seeded PRNG (mulberry32) so every run gets the same data.
function createRandom(seed) {
  return function nextInt(min, maxExclusive) {
    seed = (seed + 0x6d2b79f5) | 0;
    let t = Math.imul(seed ^ (seed >>> 15), 1 | seed);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    const r = ((t ^ (t >>> 14)) >>> 0) / 4294967296;
    return min + Math.floor(r * (maxExclusive - min));
  };
}

// size = number of catalog terms. Every run searches the same 100 queries.
// Returns { terms, queries }: terms are all different, lowercase a-z, 4 to 14 letters.
function setup(size) {
  const nextInt = createRandom(42);

  const seen = new Set();
  const terms = new Array(size);
  for (let i = 0; i < size; i++) {
    let word;
    do {
      word = makeWord(nextInt);
    } while (seen.has(word));
    seen.add(word);
    terms[i] = word;
  }

  const queries = new Array(QUERY_COUNT);
  for (let i = 0; i < TYPO_COUNT; i++) {
    // Take a real term and make one or two typing mistakes in it.
    const chars = terms[nextInt(0, size)].split("");
    const mistakes = nextInt(1, 3);
    for (let m = 0; m < mistakes; m++) {
      const at = nextInt(0, chars.length);
      switch (nextInt(0, 4)) {
        case 0: // wrong key
          chars[at] = String.fromCharCode(97 + nextInt(0, 26));
          break;
        case 1: // extra key
          chars.splice(at, 0, String.fromCharCode(97 + nextInt(0, 26)));
          break;
        case 2: // missed key
          if (chars.length > 3) chars.splice(at, 1);
          break;
        default: // swapped keys
          if (at + 1 < chars.length) [chars[at], chars[at + 1]] = [chars[at + 1], chars[at]];
          break;
      }
    }
    queries[i] = chars.join("");
  }
  for (let i = TYPO_COUNT; i < QUERY_COUNT; i++) {
    let word;
    do {
      word = makeWord(nextInt);
    } while (seen.has(word));
    queries[i] = word;
  }

  return { terms, queries };
}

// One to four syllables, like "brastoon" or "kealmix".
function makeWord(nextInt) {
  while (true) {
    let word = "";
    const syllables = nextInt(1, 5);
    for (let s = 0; s < syllables; s++) {
      word += ONSETS[nextInt(0, ONSETS.length)];
      word += VOWELS[nextInt(0, VOWELS.length)];
      word += CODAS[nextInt(0, CODAS.length)];
    }
    if (word.length >= 4 && word.length <= 14) return word;
  }
}

// One suggestion per query, in order: { query, term, distance } with the closest term
// (fewest edits; on a tie, the one that sorts first), or term = null and distance = -1
// when nothing is within MAX_DISTANCE.
function execute(batch) {
  return suggest(batch.terms, batch.queries);
}

function describe(suggestions) {
  const byDistance = new Array(MAX_DISTANCE + 1).fill(0);
  let found = 0;
  let checksum = 0;
  let example = null;
  for (let i = 0; i < suggestions.length; i++) {
    const s = suggestions[i];
    if (s.term === null) continue;
    found++;
    byDistance[s.distance]++;
    if (example === null && s.distance === MAX_DISTANCE) example = s;
    checksum += (i + 1) * (hashTerm(s.term) + s.distance);
  }
  return `${suggestions.length} queries, ${found} suggestions ` +
    `(${byDistance[0]} exact, ${byDistance[1]} at distance 1, ${byDistance[2]} at distance 2), ` +
    `${suggestions.length - found} with no match, ` +
    (example === null ? "" : `e.g. "${example.query}" → "${example.term}", `) +
    `checksum ${checksum}`;
}

// A fixed hash of the suggested term, so the checksum catches a wrong suggestion.
function hashTerm(term) {
  let hash = 0;
  for (let i = 0; i < term.length; i++) hash = (hash * 31 + term.charCodeAt(i)) % 1_000_000_007;
  return hash;
}
