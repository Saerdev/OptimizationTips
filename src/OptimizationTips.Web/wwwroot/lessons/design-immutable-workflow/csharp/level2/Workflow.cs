// The same fold and the same pure functions. Only the collection operations changed:
// Append(...).ToArray() became Add, Where(...).ToArray() became RemoveAll, and the claims
// dictionary is updated with SetItem instead of being copied.
public static class Workflow
{
    public static IReadOnlyList<Claim> Run(ClaimEvent[] events)
    {
        var final = events.Aggregate(WorkflowState.Empty, Apply);
        return [.. final.Claims.Values.OrderBy(c => c.Id)];
    }

    public static WorkflowState Apply(WorkflowState state, ClaimEvent e)
    {
        var claim = e.Kind == EventKind.Opened ? Claim.Open(e.ClaimId) : state.Claims[e.ClaimId];
        var next = Apply(claim, e);
        return state with { Claims = state.Claims.SetItem(next.Id, next) }; // O(log n), shares the rest
    }

    public static Claim Apply(Claim claim, ClaimEvent e)
    {
        bool accepted = ClaimRules.IsAllowed(claim.Status, e.Kind);
        var audited = claim with { History = claim.History.Add(new AuditEntry(e.Minute, e.Kind, accepted)) };
        if (!accepted) return audited;

        switch (e.Kind)
        {
            case EventKind.ItemAdded:
                return audited with { Items = audited.Items.Add(new LineItem(e.Code, e.AmountCents, false)) };

            case EventKind.ItemRemoved:
                return audited with { Items = audited.Items.RemoveAll(i => i.Code == e.Code) };

            case EventKind.ItemDisputed:
                int index = audited.Items.FindIndex(i => i.Code == e.Code);
                return index < 0 ? audited
                    : audited with { Items = audited.Items.SetItem(index, audited.Items[index] with { Disputed = true }) };

            case EventKind.NoteAdded:
                return audited with { Notes = audited.Notes + 1 };

            case EventKind.Approved:
                long total = 0;
                foreach (var item in audited.Items)
                    if (!item.Disputed) total += item.AmountCents;
                return audited with { Status = ClaimStatus.Approved, ApprovedCents = total };

            case EventKind.PaymentIssued:
                long paid = audited.PaidCents + e.AmountCents;
                return audited with
                {
                    Payments = audited.Payments.Add(new Payment(e.Minute, e.AmountCents)),
                    PaidCents = paid,
                    Status = paid >= audited.ApprovedCents ? ClaimStatus.Paid : ClaimStatus.Approved,
                };

            case EventKind.Reopened:
                return audited with { Status = ClaimStatus.Open };

            default:
                return audited; // Opened
        }
    }
}
