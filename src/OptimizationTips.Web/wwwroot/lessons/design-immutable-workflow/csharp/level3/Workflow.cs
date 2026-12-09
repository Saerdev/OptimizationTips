// Same rules, same order of events, but the hot path mutates: each event updates one claim's
// builder in place. Immutability moves to the boundary, where Run freezes every claim once.
public static class Workflow
{
    public static IReadOnlyList<Claim> Run(ClaimEvent[] events)
    {
        var claims = new Dictionary<int, ClaimBuilder>();
        foreach (var e in events)
        {
            if (e.Kind == EventKind.Opened) claims[e.ClaimId] = new ClaimBuilder(e.ClaimId);
            Apply(claims[e.ClaimId], e);
        }

        var result = new List<Claim>(claims.Count);
        foreach (var builder in claims.Values.OrderBy(b => b.Id))
            result.Add(builder.Freeze());
        return result;
    }

    static void Apply(ClaimBuilder claim, ClaimEvent e)
    {
        bool accepted = ClaimRules.IsAllowed(claim.Status, e.Kind);
        claim.History.Add(new AuditEntry(e.Minute, e.Kind, accepted));
        if (!accepted) return;

        switch (e.Kind)
        {
            case EventKind.ItemAdded:
                claim.Items.Add(new LineItem(e.Code, e.AmountCents, false));
                break;

            case EventKind.ItemRemoved:
                claim.Items.RemoveAll(i => i.Code == e.Code);
                break;

            case EventKind.ItemDisputed:
                int index = claim.Items.FindIndex(i => i.Code == e.Code);
                if (index >= 0) claim.Items[index] = claim.Items[index] with { Disputed = true };
                break;

            case EventKind.NoteAdded:
                claim.Notes++;
                break;

            case EventKind.Approved:
                long total = 0;
                foreach (var item in claim.Items)
                    if (!item.Disputed) total += item.AmountCents;
                claim.ApprovedCents = total;
                claim.Status = ClaimStatus.Approved;
                break;

            case EventKind.PaymentIssued:
                claim.Payments.Add(new Payment(e.Minute, e.AmountCents));
                claim.PaidCents += e.AmountCents;
                claim.Status = claim.PaidCents >= claim.ApprovedCents ? ClaimStatus.Paid : ClaimStatus.Approved;
                break;

            case EventKind.Reopened:
                claim.Status = ClaimStatus.Open;
                break;
        }
    }
}
