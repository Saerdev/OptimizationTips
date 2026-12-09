## The ticket

> **HELP-904:** Auto-routing support tickets to the right queue used to be instant. Since the vocabulary was expanded to 50,000 words, every batch of incoming tickets takes so long that agents start picking tickets by hand before the router has finished.

When a support ticket comes in, a small model decides which of 8 queues it goes to (billing, shipping, returns, account access, ...). It's a classic **bag-of-words** linear classifier: count how often each vocabulary word occurs in the ticket, multiply those counts by one weight per word for each queue, add a bias, and pick the queue with the highest score. In scikit-learn terms, a `CountVectorizer` followed by a `LogisticRegression`.

The C# port turns each ticket into a feature vector the way the textbook draws it: an array with **one slot per vocabulary word**, holding that word's count. With a 5,000-word vocabulary that was fine. The new vocabulary has 50,000 words, and a ticket uses about 170 different ones. So every ticket allocates a 200 KB array that is **99.7% zeros**, and multiplies every one of those zeros by 8 weights.

### What you'll learn

- What "sparse" means, and how to tell when a dense array is mostly wasted work
- How much a 50,000-slot vector costs per document: allocation, memory and arithmetic
- Storing only the non-zeros: first in a `Dictionary`, then in the **CSR** format that SciPy, scikit-learn and PyTorch use
- Why skipping the zeros changes the *complexity*, not just the constant
