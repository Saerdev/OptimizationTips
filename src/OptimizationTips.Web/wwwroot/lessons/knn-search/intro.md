## The ticket

> **RECO-412:** The "You may also like" strip on product pages loads a second after everything else, and during sales it times out and shows nothing. It's 10 products. Why does it take so long?

The recommendation model turns every product into an **embedding**: 32 numbers, chosen so that similar products end up close together. "You may also like" is then a **k-nearest-neighbour** search: take the embedding of the product being viewed, and find the 10 catalog products whose embeddings are closest (smallest squared Euclidean distance). The catalog has 25,000 products, and the service answers the pages being viewed in batches of a few hundred.

The first version is four lines of LINQ: measure the distance to every product, sort by distance, take 10. With a test catalog of 2,000 products it was instant. With 25,000, every query does 800,000 multiply-adds and sorts 25,000 results, to keep 10 of them.

Each product also has a **category** in the shop (running shoes, phone cases, ...). Nobody thought it mattered for this feature. It will.

### What you'll learn

- Why "compute everything, sort, take 10" wastes most of its work, and what a bounded top-k heap saves
- **Early exit**: stopping a distance computation as soon as the candidate can't win
- A **clustered index** and the **triangle inequality**: skipping almost the whole catalog with answers that are still provably exact
- How vector databases (FAISS, pgvector, Qdrant, ...) do this at scale, and why they often trade exactness for speed
