public static class Solution
{
    public static async Task<List<UserProfile>> LoadProfilesAsync(List<int> userIds, UserApi api)
    {
        var profiles = new List<UserProfile>();

        foreach (var id in userIds)
        {
            // Looks asynchronous, and it is: the thread isn't blocked. But the *loop* still waits
            // for each response before it even sends the next request.
            var profile = await api.GetUserAsync(id);
            profiles.Add(profile);
        }

        return profiles;
    }
}
