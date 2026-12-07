## The ticket

> **GAME-231:** Show "Beat X to make the top 10!" under the live leaderboard during tournaments.

Scores stream in from game servers one at a time. After each one arrives, the UI needs the current **cutoff**: the 10th-best score so far (or the lowest score, while fewer than 10 players have finished). The analytics team also wants every cutoff recorded, so they can chart how hard it was to break into the top 10 as the tournament went on.

The obvious solution: add the new score to the list, sort the list best-first, read position 10. It's three lines, it's clearly correct, and it's instant in the demo with 50 test scores.

The first real tournament has a few thousand players. The leaderboard service falls behind, and by the evening each new score takes noticeably longer to process than the one before. Nobody changed the code; there's just more data, and the code re-does **all** of its work every time one score arrives.

### What you'll learn

- Why "sort after every insert" is O(n² log n) for the whole stream
- Keeping a collection sorted with binary search + insert, and what that still costs
- The **top-k** pattern: a min-heap that holds only the k items you care about
- Answering only the question that was asked (you need the 10th score, not a full ranking)
