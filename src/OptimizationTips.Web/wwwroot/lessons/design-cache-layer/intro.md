## The ticket

> **SHOP-1184:** The catalog database is at 90% CPU every morning between 9 and 11, and product pages slow down with it. Almost all of the load is the same few hundred `SELECT * FROM products WHERE id = @id` queries, over and over. The DBAs would like us to stop.

The catalog service sits between the storefront and the products table. Product pages, listing pages and the cart call `GetProduct(id)`; the stock feed from the warehouses calls `UpdateProduct(id, price, stock)` whenever a sale or a delivery changes a product. The service is a textbook layered design: `CatalogService` holds the business rules, and an `IProductRepository` hides the storage. The only implementation runs one query per call. Every read is fresh, and there's nothing in the code to get wrong.

It was fine while the shop was small. Now the catalog has **20,000 products**, and the traffic is anything but even: the homepage, the deals page and the top sellers of each category put **about 400 products** in front of nearly every visitor, and the most popular one is read thousands of times an hour. Its price changes maybe twice a day. The database answers the same question again and again, and each answer is a round trip: the query is sent, parsed and executed, and the row comes back over the network and is turned into an object.

In this lesson the "database" lives in the browser, so a query is modelled as about 6 µs of CPU work. A real round trip is closer to **0.2–1 ms**: everything you measure here, production does 30–150 times slower.

### What you'll learn

- Why a clean repository design puts a round trip on every read, even when the answer never changes
- Adding a cache as a **decorator**, without touching the service or the code that calls it
- Why "clear everything on any write" is correct but throws away most of the cache's value, and how a **hit rate** shows it
- **Bounded caches**: LRU eviction, choosing a size from the traffic, and invalidating only the key that changed
- What every cache costs you: staleness, memory, races, and the cases where it's the wrong tool
