// "People you may know": friends of your friends, ranked by how many mutual friends you share.

public static class Suggestions
{
    public static List<UserSuggestions> Compute(SocialGraph graph, int[] userIds)
    {
        var results = new List<UserSuggestions>(userIds.Length);
        foreach (int userId in userIds)
            results.Add(new UserSuggestions(userId, ForUser(graph.Find(userId))));
        return results;
    }

    static Suggestion[] ForUser(User user)
    {
        // Don't suggest the user themselves, or people they're already friends with.
        var excluded = new HashSet<User>(user.Friends) { user };

        var mutualFriends = new Dictionary<User, int>();
        foreach (var friend in user.Friends)
        {
            foreach (var candidate in friend.Friends)
            {
                if (!excluded.Contains(candidate))
                    mutualFriends[candidate] = mutualFriends.GetValueOrDefault(candidate) + 1;
            }
        }

        var top = new Suggestion[Rules.MaxSuggestions];
        int count = 0;
        foreach (var (candidate, mutual) in mutualFriends)
            count = Rules.Offer(top, count, candidate.Id, mutual);
        return top[..count];
    }
}
