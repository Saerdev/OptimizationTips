// The public model is level 1's again: an immutable Claim with plain arrays, exactly what
// readers get. What's new is ClaimBuilder: a mutable working copy that only the workflow can
// see, frozen into a Claim once, at the boundary.
public sealed record Claim(
    int Id,
    ClaimStatus Status,
    LineItem[] Items,
    Payment[] Payments,
    AuditEntry[] History,
    long ApprovedCents,
    long PaidCents,
    int Notes);

// Mutable on purpose, and never handed out: callers only ever see the Claim from Freeze().
public sealed class ClaimBuilder(int id)
{
    public int Id { get; } = id;
    public ClaimStatus Status { get; set; } = ClaimStatus.Open;
    public List<LineItem> Items { get; } = [];
    public List<Payment> Payments { get; } = [];
    public List<AuditEntry> History { get; } = [];
    public long ApprovedCents { get; set; }
    public long PaidCents { get; set; }
    public int Notes { get; set; }

    // Copies each list once into an array the Claim owns: later changes to the builder can't leak.
    public Claim Freeze() => new(Id, Status, [.. Items], [.. Payments], [.. History], ApprovedCents, PaidCents, Notes);
}
