function topWords(text, count) {
  // Each distinct word gets a small integer id. ids maps word -> id; words and counts are
  // indexed by id, so a word we've seen before costs one Map lookup and an array increment.
  const ids = new Map();
  const words = [];
  const counts = [];

  let start = -1;              // where the current word started, or -1 between words
  let needsLowercase = false;  // only "Great" and "I" need toLowerCase(), not "great"

  // One pass over the character codes. i === text.length acts as a final separator.
  for (let i = 0; i <= text.length; i++) {
    const c = i < text.length ? text.charCodeAt(i) : 32;

    // The separators: whitespace (space, \n, \r, \t) and , . ! ?
    if (c === 32 || c === 10 || c === 13 || c === 9 || c === 44 || c === 46 || c === 33 || c === 63) {
      if (start >= 0) {
        let word = text.slice(start, i);
        if (needsLowercase) word = word.toLowerCase();

        const id = ids.get(word);
        if (id === undefined) {
          ids.set(word, words.length);
          words.push(word);
          counts.push(1);
        } else {
          counts[id]++;
        }
        start = -1;
        needsLowercase = false;
      }
    } else {
      if (start < 0) start = i;
      if ((c >= 65 && c <= 90) || c > 127) needsLowercase = true; // A-Z, or anything non-ASCII
    }
  }

  // More occurrences wins; ties go to the alphabetically first word (ordinal).
  function isBetter(n, word, other) {
    return n > other.count || (n === other.count && word < other.word);
  }

  // We only need the best `count` entries, so don't sort all of them: keep a small array
  // of the leaders, best first. Most words lose to the current last place straight away.
  const top = [];
  for (let id = 0; id < words.length; id++) {
    const n = counts[id];
    const word = words[id];
    if (top.length === count && !isBetter(n, word, top[top.length - 1])) continue;

    let i = top.length;
    while (i > 0 && isBetter(n, word, top[i - 1])) i--;
    top.splice(i, 0, { word, count: n });
    if (top.length > count) top.pop();
  }
  return top;
}
