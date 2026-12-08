## The ticket

> **STOCK-188:** The restock service can't keep up with the point-of-sale feed on Saturdays. Sales are processed minutes late and shelves run empty before the warehouse is told.

The service reads every sale from every till in the chain: *store 7 sold 3 units of product 112*. It keeps a running count of units sold for each **(store, product)** pair, and each time a pair sells another full shelf (100 units), it sends the warehouse a restock request.

The first version needed a dictionary keyed by two IDs, and the quickest way to make one key out of two IDs is to glue them into a string: `$"{storeId}-{productId}"`, giving keys like `"7-112"`. It's readable, it shows up nicely in the debugger, and it works.

On a quiet weekday nobody notices. On a busy Saturday the feed delivers hundreds of thousands of sales an hour, and the profiler shows the service spending most of its time formatting integers, allocating little strings and hashing them. The dictionary itself is fine; it's the **key** that's expensive, and it's rebuilt from scratch for every single sale.

### What you'll learn

- What a string key really costs: formatting, an allocation, and hashing every character, on every lookup
- Using a `ValueTuple` (or a `record struct`) as a composite key
- Packing two small IDs into one number, and a packing trap that makes it *slower* than strings
- When the key space is small and dense, replacing the dictionary with a flat array
