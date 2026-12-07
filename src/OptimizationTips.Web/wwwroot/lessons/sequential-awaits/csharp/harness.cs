// The harness builds the test data and calls your Solution. It's identical for every level,
// so the timings compare like with like. Setup is not timed; Execute is.

public sealed record UserProfile(int Id, string DisplayName);

// A stand-in for the real user service's HTTP client. Every call takes LatencyMs, and like a
// real API it will only work on a few requests at once: extra requests wait for a free slot.
public sealed class UserApi
{
    public const int LatencyMs = 20;
    public const int MaxRequestsInFlight = 6;

    readonly SemaphoreSlim slots = new(MaxRequestsInFlight);
    int callCount;

    public int CallCount => callCount;

    public async Task<UserProfile> GetUserAsync(int id)
    {
        Interlocked.Increment(ref callCount);

        await slots.WaitAsync();          // wait for one of the 6 connections
        try
        {
            await Task.Delay(LatencyMs);  // the network round trip
        }
        finally
        {
            slots.Release();
        }

        return new UserProfile(id, $"User #{id}");
    }
}

public sealed record Input(List<int> UserIds);

public static class Harness
{
    // size = number of user IDs to load. Only a quarter of them are unique: the IDs come from the
    // authors of recent comments, and the same few people comment a lot.
    public static Input Setup(int size)
    {
        var random = new Random(42);

        var unique = new HashSet<int>();
        while (unique.Count < Math.Max(1, size / 4))
            unique.Add(random.Next(10_000, 100_000));
        var pool = unique.ToList();

        // Every unique ID appears at least once, the rest are repeats, all shuffled together.
        var ids = new List<int>(pool);
        while (ids.Count < size)
            ids.Add(pool[random.Next(pool.Count)]);
        for (int i = ids.Count - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            (ids[i], ids[j]) = (ids[j], ids[i]);
        }

        return new Input(ids);
    }

    public static async Task<List<UserProfile>> Execute(Input input)
    {
        var api = new UserApi();
        var profiles = await Solution.LoadProfilesAsync(input.UserIds, api);
        Console.WriteLine($"API calls: {api.CallCount}");
        return profiles;
    }

    public static string Describe(List<UserProfile> profiles)
    {
        long checksum = 0;
        for (int i = 0; i < profiles.Count; i++)
            checksum += (long)profiles[i].Id * (i % 7 + 1);

        int distinct = profiles.Select(p => p.Id).Distinct().Count();
        return $"{profiles.Count} profiles ({distinct} distinct users), " +
               $"first: {profiles[0].DisplayName}, last: {profiles[^1].DisplayName}, checksum {checksum}";
    }
}
