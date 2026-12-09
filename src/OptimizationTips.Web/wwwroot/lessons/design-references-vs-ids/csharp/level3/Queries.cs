// "People you may know" over handles: arrays indexed by handle replace every set and dictionary.

public static class Suggestions
{
    const int Excluded = int.MinValue;   // so far below zero that counting up never reaches 0 again

    public static List<UserSuggestions> Compute(SocialGraph graph, int[] userIds)
    {
        int[] offsets = graph.Offsets, targets = graph.Targets, ids = graph.Ids;

        // One counter per user (indexed by handle) and the list of handles this query touched.
        // Allocated once and shared by all queries: each query puts back the zeros it changed.
        var mutual = new int[graph.UserCount];
        var candidates = new int[graph.UserCount];

        var results = new List<UserSuggestions>(userIds.Length);
        foreach (int userId in userIds)
        {
            int user = graph.HandleOf(userId);   // real id -> handle, once per query
            int start = offsets[user], end = offsets[user + 1];

            // The user and their friends never become candidates.
            mutual[user] = Excluded;
            for (int i = start; i < end; i++)
                mutual[targets[i]] = Excluded;

            int found = 0;
            for (int i = start; i < end; i++)
            {
                int friend = targets[i];
                for (int j = offsets[friend], last = offsets[friend + 1]; j < last; j++)
                {
                    int candidate = targets[j];
                    if (mutual[candidate]++ == 0)        // first mutual friend: a new candidate
                        candidates[found++] = candidate;
                }
            }

            var top = new Suggestion[Rules.MaxSuggestions];
            int count = 0, cutoff = 0;                   // cutoff: 5th place's count once the list is full
            for (int k = 0; k < found; k++)
            {
                int candidate = candidates[k];
                int m = mutual[candidate];
                mutual[candidate] = 0;                   // put the zero back for the next query
                if (m < cutoff)
                    continue;                            // most candidates: one compare, no call
                count = Rules.Offer(top, count, ids[candidate], m);
                if (count == Rules.MaxSuggestions)
                    cutoff = top[count - 1].MutualFriends;
            }
            mutual[user] = 0;
            for (int i = start; i < end; i++)
                mutual[targets[i]] = 0;

            results.Add(new UserSuggestions(userId, top[..count]));
        }
        return results;
    }
}
