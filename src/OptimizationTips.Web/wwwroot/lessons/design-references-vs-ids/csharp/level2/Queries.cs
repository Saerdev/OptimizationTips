// "People you may know", walking ids: every hop is a dictionary lookup, every set holds ints.

public static class Suggestions
{
    public static List<UserSuggestions> Compute(SocialGraph graph, int[] userIds)
    {
        var results = new List<UserSuggestions>(userIds.Length);
        foreach (int userId in userIds)
            results.Add(new UserSuggestions(userId, ForUser(graph, userId)));
        return results;
    }

    static Suggestion[] ForUser(SocialGraph graph, int userId)
    {
        var friends = graph.FriendsOf(userId);

        // Don't suggest the user themselves, or people they're already friends with.
        var excluded = new HashSet<int>(friends.Length + 1) { userId };
        foreach (int friendId in friends)
            excluded.Add(friendId);

        var mutualFriends = new Dictionary<int, int>();
        foreach (int friendId in friends)
        {
            foreach (int candidateId in graph.FriendsOf(friendId))
            {
                if (!excluded.Contains(candidateId))
                    mutualFriends[candidateId] = mutualFriends.GetValueOrDefault(candidateId) + 1;
            }
        }

        var top = new Suggestion[Rules.MaxSuggestions];
        int count = 0;
        foreach (var (candidateId, mutual) in mutualFriends)
            count = Rules.Offer(top, count, candidateId, mutual);
        return top[..count];
    }
}
