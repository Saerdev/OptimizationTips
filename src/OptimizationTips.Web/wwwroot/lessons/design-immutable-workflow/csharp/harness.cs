// The harness builds a day of claim events and replays them through Workflow.Run. It's identical
// for every level. Setup is not timed; Execute is.

public enum ClaimStatus { Open, Approved, Paid }

public enum EventKind { Opened, ItemAdded, ItemRemoved, ItemDisputed, NoteAdded, Approved, PaymentIssued, Reopened }

// What happened, as it arrives from the claims portal and the adjusters' tools.
// Code is the line item it refers to; AmountCents is the item's cost or the payment.
public readonly record struct ClaimEvent(EventKind Kind, int ClaimId, int Code, long AmountCents, int Minute);

public sealed record LineItem(int Code, long AmountCents, bool Disputed);
public sealed record Payment(int Minute, long AmountCents);
public sealed record AuditEntry(int Minute, EventKind Kind, bool Accepted);

// The business rules every design shares: which events a claim accepts in which status.
// A rejected event is still written to the claim's audit history.
public static class ClaimRules
{
    public static bool IsAllowed(ClaimStatus status, EventKind kind) => kind switch
    {
        EventKind.ItemAdded or EventKind.ItemRemoved or EventKind.ItemDisputed or EventKind.Approved => status == ClaimStatus.Open,
        EventKind.PaymentIssued => status == ClaimStatus.Approved,
        EventKind.Reopened => status != ClaimStatus.Open,
        _ => true, // Opened, NoteAdded
    };
}

public sealed record Input(ClaimEvent[] Events);

public static class Harness
{
    // size = claims handled in the day. Each claim gets 20-120 events (mostly line items from the
    // repair shop's estimate), and the events of all claims arrive interleaved.
    public static Input Setup(int size)
    {
        var random = new Random(42);
        var perClaim = new List<ClaimEvent>[size];
        for (int id = 0; id < size; id++)
        {
            var list = perClaim[id] = [];
            list.Add(new(EventKind.Opened, id, 0, 0, 0));
            int code = 0;
            int rounds = random.Next(100) < 15 ? 2 : 1; // some claims are reopened for a supplement
            for (int round = 0; round < rounds; round++)
            {
                if (round > 0) list.Add(new(EventKind.Reopened, id, 0, 0, 0));
                int items = random.Next(15, 60);
                for (int k = 0; k < items; k++)
                {
                    list.Add(new(EventKind.ItemAdded, id, ++code, random.Next(500, 250_000), 0));
                    int roll = random.Next(100);
                    if (roll < 6) list.Add(new(EventKind.ItemDisputed, id, 1 + random.Next(code), 0, 0));
                    else if (roll < 10) list.Add(new(EventKind.ItemRemoved, id, 1 + random.Next(code), 0, 0));
                    else if (roll < 22) list.Add(new(EventKind.NoteAdded, id, 0, 0, 0));
                }
                if (random.Next(100) < 5) list.Add(new(EventKind.PaymentIssued, id, 0, 10_000, 0)); // too early: rejected
                list.Add(new(EventKind.Approved, id, 0, 0, 0));
                if (random.Next(100) < 4) list.Add(new(EventKind.ItemAdded, id, ++code, 1_000, 0)); // too late: rejected
                // Paid in one to three instalments; the amounts are checked against the approval.
                int instalments = random.Next(1, 4);
                for (int p = 0; p < instalments; p++)
                    list.Add(new(EventKind.PaymentIssued, id, 0, random.Next(1_000_000, 5_000_000), 0));
            }
        }

        // Interleave: at each step, the next event comes from a random claim that still has some.
        var cursor = new int[size];
        var active = new List<int>(Enumerable.Range(0, size));
        var events = new List<ClaimEvent>();
        while (active.Count > 0)
        {
            int slot = random.Next(active.Count);
            int id = active[slot];
            events.Add(perClaim[id][cursor[id]++] with { Minute = events.Count / 50 });
            if (cursor[id] == perClaim[id].Count)
            {
                active[slot] = active[^1];
                active.RemoveAt(active.Count - 1);
            }
        }
        return new Input([.. events]);
    }

    public static IReadOnlyList<Claim> Execute(Input input) => Workflow.Run(input.Events);

    public static string Describe(IReadOnlyList<Claim> claims)
    {
        int open = 0, approved = 0, paid = 0, items = 0, disputed = 0, payments = 0, history = 0, rejected = 0;
        long approvedCents = 0, paidCents = 0, checksum = 0;
        foreach (var claim in claims)
        {
            if (claim.Status == ClaimStatus.Open) open++;
            else if (claim.Status == ClaimStatus.Approved) approved++;
            else paid++;
            approvedCents += claim.ApprovedCents;
            paidCents += claim.PaidCents;
            int position = 0;
            foreach (var item in claim.Items)
            {
                items++;
                if (item.Disputed) disputed++;
                checksum = checksum * 31 + item.Code * 7 + item.AmountCents + (item.Disputed ? 1 : 0) + ++position;
            }
            foreach (var payment in claim.Payments)
            {
                payments++;
                checksum = checksum * 17 + payment.Minute + payment.AmountCents;
            }
            foreach (var entry in claim.History)
            {
                history++;
                if (!entry.Accepted) rejected++;
                checksum = checksum * 3 + entry.Minute + (int)entry.Kind;
            }
            checksum += claim.Id * 1_000_003L + claim.Notes;
        }
        return $"{claims.Count} claims ({open} open, {approved} approved, {paid} paid), {items} items ({disputed} disputed), " +
               $"{payments} payments, approved {approvedCents / 100m:F2}, paid {paidCents / 100m:F2}, " +
               $"{history} audit entries ({rejected} rejected), checksum {checksum}";
    }
}
