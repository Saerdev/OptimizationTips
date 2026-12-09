// The workflow is a fold: state = Apply(state, event), for every event, with pure functions.
// No method changes anything it's given, so each step is trivial to test and to replay.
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

        // The new state: the old one with this claim replaced.
        var claims = new Dictionary<int, Claim>(state.Claims) { [next.Id] = next };
        return state with { Claims = claims };
    }

    public static Claim Apply(Claim claim, ClaimEvent e)
    {
        bool accepted = ClaimRules.IsAllowed(claim.Status, e.Kind);
        var audited = claim with { History = claim.History.Append(new AuditEntry(e.Minute, e.Kind, accepted)).ToArray() };
        if (!accepted) return audited;

        switch (e.Kind)
        {
            case EventKind.ItemAdded:
                return audited with { Items = audited.Items.Append(new LineItem(e.Code, e.AmountCents, false)).ToArray() };

            case EventKind.ItemRemoved:
                return audited with { Items = audited.Items.Where(i => i.Code != e.Code).ToArray() };

            case EventKind.ItemDisputed:
                return audited with { Items = audited.Items.Select(i => i.Code == e.Code ? i with { Disputed = true } : i).ToArray() };

            case EventKind.NoteAdded:
                return audited with { Notes = audited.Notes + 1 };

            case EventKind.Approved:
                return audited with
                {
                    Status = ClaimStatus.Approved,
                    ApprovedCents = audited.Items.Where(i => !i.Disputed).Sum(i => i.AmountCents),
                };

            case EventKind.PaymentIssued:
                long paid = audited.PaidCents + e.AmountCents;
                return audited with
                {
                    Payments = audited.Payments.Append(new Payment(e.Minute, e.AmountCents)).ToArray(),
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
