public static class Solution
{
    public static async Task<List<UserProfile>> LoadProfilesAsync(List<int> userIds, UserApi api)
    {
        // Ask for each user once, no matter how many times they appear.
        List<int> uniqueIds = userIds.Distinct().ToList();

        UserProfile[] fetched = await Task.WhenAll(uniqueIds.Select(id => api.GetUserAsync(id)));

        // Index the answers by ID, then rebuild the list in the caller's original order,
        // duplicates included.
        var byId = new Dictionary<int, UserProfile>(fetched.Length);
        foreach (var profile in fetched)
            byId[profile.Id] = profile;

        var profiles = new List<UserProfile>(userIds.Count);
        foreach (var id in userIds)
            profiles.Add(byId[id]);

        return profiles;
    }
}
