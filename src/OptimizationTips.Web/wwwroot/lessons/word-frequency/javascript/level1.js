function topWords(text, count) {
  // split() leaves an empty string at the end (the text ends with a separator), so drop those.
  const words = text.toLowerCase().split(/[\s,.!?]+/).filter((w) => w !== "");

  // Collect the distinct words...
  const uniqueWords = [];
  for (const word of words) {
    if (!uniqueWords.includes(word)) { // a scan of every unique word so far
      uniqueWords.push(word);
    }
  }

  // ...then count how often each one appears.
  return uniqueWords
    .map((u) => ({ word: u, count: words.filter((w) => w === u).length })) // a scan of every word, per unique word
    .sort((a, b) => b.count - a.count || a.word.localeCompare(b.word))
    .slice(0, count);
}
