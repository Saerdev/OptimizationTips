function topWords(text, count) {
  const words = text.toLowerCase().split(/[\s,.!?]+/);

  // One pass: each word is a hash lookup, not a scan.
  const counts = new Map();
  for (const word of words) {
    if (word === "") continue; // split() leaves an empty string at the end
    counts.set(word, (counts.get(word) ?? 0) + 1);
  }

  return [...counts]
    .map(([word, n]) => ({ word, count: n }))
    // Ties go to the alphabetically first word. < compares UTF-16 code units (ordinal),
    // which is fast and gives the same answer on every machine, unlike localeCompare.
    .sort((a, b) => b.count - a.count || (a.word < b.word ? -1 : a.word > b.word ? 1 : 0))
    .slice(0, count);
}
