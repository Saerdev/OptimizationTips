## The ticket

> **BILL-614:** Month-end billing for the big enterprise accounts now runs for minutes, and finance re-runs it after every late correction. The profiler doesn't point at anything: no hot function, just "time spread over LineItem methods". Can you take a look?

Billing turns a month of invoice lines into invoice totals, tax, booked revenue, sales commission and the revenue recognized this month. There are six kinds of line: subscriptions, metered API usage, one-time fees, support plans, hardware and credits. Each prices itself differently and has its own rules: support is tax-exempt, hardware is taxed at the reduced rate, only subscriptions and support get the customer's contract discount, each kind pays its own commission rate, and a subscription billed for a year up front is recognized one month at a time.

The code is a showcase of object-oriented design. An abstract `LineItem` declares what every line can do; each kind is a small subclass that overrides what's different. The shared rules ("tax is charged on the discounted amount") are written once in the base class. The billing run is seven tiny calculators, each owned by a different team, that only ever talk to `LineItem`, so adding a seventh kind of charge never touches them.

The profiler is right that there's no single hot function. The cost is in the *calls*: about thirty-five virtual calls per line, on a list where the kinds are mixed in invoice order, for two million lines.

### What you'll learn

- What a virtual call costs: an indirect jump the CPU has to predict, and a function the compiler can't inline
- How base-class "template" rules and separate passes multiply the calls per item
- How `sealed` types in homogeneous lists let the JIT call and inline methods directly
- Turning per-type behaviour into data: a rules table and one tight loop per type, with the type decided once per batch instead of once per item
- What the class hierarchy gave you, and when it's worth keeping
