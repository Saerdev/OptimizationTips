## The ticket

> **OPS-238:** The "Export mailing list" button times out for our larger customers. Small accounts are fine.

The export was one of your first tasks. Marketing wants every customer's number, name, email and address as a CSV file they can load into their mailing tool. The code loads the customers, turns each one into a line of comma-separated text, glues the lines together and returns the file. With the 50 customers in the test account it finishes before you can blink.

Now an account with a few thousand customers presses the button and the request sits there long enough for the load balancer to give up. Profiling shows almost no time in the database. Nearly all of it is spent in the loop that builds the text, and the memory graph during the export looks like a saw blade.

The loop does one small, innocent-looking thing per customer. The problem is what that thing costs once the file has already grown large.

### What you'll learn

- Why `+=` on a string inside a loop is O(n²), even though it looks like O(n)
- How `StringBuilder` avoids copying the text over and over
- How hidden temporary strings sneak back in, and how to avoid them
- Why sizing a buffer up front helps
