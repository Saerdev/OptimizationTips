// Immutable all the way down. A Claim never changes: an event produces a new Claim, and a new
// WorkflowState that holds it. Any snapshot can be handed to a report, a UI or another thread
// and it will never change under them.
public sealed record Claim(
    int Id,
    ClaimStatus Status,
    LineItem[] Items,
    Payment[] Payments,
    AuditEntry[] History,
    long ApprovedCents,
    long PaidCents,
    int Notes)
{
    public static Claim Open(int id) => new(id, ClaimStatus.Open, [], [], [], 0, 0, 0);
}

// Every claim being handled today, by Id.
public sealed record WorkflowState(IReadOnlyDictionary<int, Claim> Claims)
{
    public static readonly WorkflowState Empty = new(new Dictionary<int, Claim>());
}
