// The harness builds the test data and calls your solution. It's identical for every level,
// so the timings compare like with like. setup() is not timed; execute() is.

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

// The words people actually use most in reviews. The rest of the vocabulary is a long tail of
// rarer words (product names, typos, ...), generated below from syllables.
const COMMON_WORDS = [
  "the", "and", "i", "it", "a", "to", "is", "was", "this", "for", "my", "great", "product",
  "not", "but", "with", "very", "of", "in", "good", "delivery", "fast", "quality", "love",
  "would", "recommend", "price", "after", "works", "again", "order", "arrived", "box", "just",
  "like", "really", "use", "than", "one", "day", "time", "item", "bought", "easy", "so", "well",
  "perfect", "better", "worth", "money", "size", "broke", "cheap", "nice", "happy", "service",
  "customer", "week", "return", "packaging", "expected", "battery", "screen", "color", "small",
];

const SYLLABLES = [
  "ba", "be", "bo", "ca", "co", "da", "de", "di", "fa", "fo", "ga", "go", "ha", "ka", "ki", "la",
  "le", "li", "lo", "ma", "me", "mi", "mo", "na", "ne", "no", "pa", "pe", "po", "ra", "re", "ri",
  "ro", "sa", "se", "si", "so", "ta", "te", "ti", "to", "va", "ve", "vi", "za", "zo", "ex", "on",
];

const VOCABULARY_SIZE = 2_000;

// size = number of reviews, about 16 words each.
function setup(size) {
  const nextInt = createRandom(42);

  // Build the vocabulary: common words first, then unique made-up words.
  const vocabulary = [...COMMON_WORDS];
  const seen = new Set(COMMON_WORDS);
  while (vocabulary.length < VOCABULARY_SIZE) {
    const syllableCount = nextInt(2, 5);
    let word = "";
    for (let p = 0; p < syllableCount; p++) word += SYLLABLES[nextInt(0, SYLLABLES.length)];
    if (!seen.has(word)) {
      seen.add(word);
      vocabulary.push(word);
    }
  }

  // Zipf-like: the word at rank r is picked with weight 1 / (r + 1).
  const cumulative = new Float64Array(vocabulary.length);
  let sum = 0;
  for (let r = 0; r < cumulative.length; r++) {
    sum += 1 / (r + 1);
    cumulative[r] = sum;
  }

  function nextWord() {
    const target = (nextInt(0, 1 << 30) / (1 << 30)) * sum;
    let lo = 0;
    let hi = cumulative.length - 1;
    while (lo < hi) {
      const mid = (lo + hi) >> 1;
      if (cumulative[mid] < target) lo = mid + 1;
      else hi = mid;
    }
    return vocabulary[lo];
  }

  const parts = [];
  for (let review = 0; review < size; review++) {
    const sentences = nextInt(1, 4);
    for (let s = 0; s < sentences; s++) {
      const words = nextInt(4, 13);
      for (let w = 0; w < words; w++) {
        let word = nextWord();
        if (w === 0 || word === "i") word = word[0].toUpperCase() + word.slice(1); // "Great", "I"
        parts.push(word);
        if (w < words - 1) parts.push(nextInt(0, 12) === 0 ? ", " : " ");
      }

      const end = nextInt(0, 10);
      parts.push(end < 6 ? "." : end < 9 ? "!" : "?");
      parts.push(s < sentences - 1 ? " " : "\n");
    }
  }

  return parts.join("");
}

function execute(text) {
  return topWords(text, 10);
}

function describe(top) {
  return `top ${top.length}: ` + top.map((w) => `${w.word}=${w.count}`).join(", ");
}
