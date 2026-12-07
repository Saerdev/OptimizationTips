## The ticket

> **OPS-977:** Add an "errors by service" summary to the incident report tool. Given a time window, count the ERROR lines per service.

The logs are plain text, one entry per line:

```
2024-03-15T10:23:45.123Z ERROR [PaymentService] Timeout calling bank API (attempt 3)
2024-03-15T10:23:45.311Z INFO [OrderService] Request completed in 41 ms
   at PaymentService.Handlers.ProcessAsync(Request request)
```

Most lines are INFO and DEBUG chatter; about 1 in 20 is an ERROR. Some errors are followed by stack-trace lines that aren't log entries at all.

A regular expression is the natural tool: one pattern pulls out the timestamp, the level and the service name. Parse the timestamp, check the window, count. It works on the sample file from the ticket in a blink.

Then someone runs it against a real incident: a few hours of logs from a busy cluster, tens of millions of lines. The tool that took a blink now takes minutes, and the people waiting for it are in the middle of an outage.

### What you'll learn

- Why constructing a `Regex` is expensive, and why you should build it once
- Rejecting the common case early: don't fully parse lines you're about to throw away
- Comparing ISO-8601 timestamps as text instead of parsing them
- Parsing with `ReadOnlySpan<char>` and looking up dictionary keys without allocating strings
