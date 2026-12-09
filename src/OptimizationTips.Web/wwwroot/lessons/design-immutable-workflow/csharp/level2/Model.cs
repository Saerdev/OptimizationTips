using System.Collections.Immutable;

// Still immutable all the way down, but the collections are persistent: a new version shares
// almost all of its structure with the old one, so "add one entry" copies a few tree nodes
// instead of the whole collection.
public sealed record Claim(
    int Id,
    ClaimStatus Status,
    ImmutableList<LineItem> Items,
    ImmutableList<Payment> Payments,
    ImmutableList<AuditEntry> History,
    long ApprovedCents,
    long PaidCents,
    int Notes)
{
    public static Claim Open(int id) => new(id, ClaimStatus.Open, [], [], [], 0, 0, 0);
}

public sealed record WorkflowState(ImmutableDictionary<int, Claim> Claims)
{
    public static readonly WorkflowState Empty = new(ImmutableDictionary<int, Claim>.Empty);
}
