public static class Solution
{
    public static async Task<List<UserProfile>> LoadProfilesAsync(List<int> userIds, UserApi api)
    {
        // Start every request first (each call returns a Task that is already running),
        // then wait for all of them together.
        var tasks = userIds.Select(id => api.GetUserAsync(id));

        // WhenAll returns the results in the same order as the tasks, not in finishing order.
        UserProfile[] profiles = await Task.WhenAll(tasks);

        return profiles.ToList();
    }
}
