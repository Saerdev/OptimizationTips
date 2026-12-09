// The same graph with ids instead of references: profiles and friend lists are looked up by user id.

public sealed class UserProfile
{
    public int Id { get; }
    public string Handle { get; }
    public string Name { get; }
    public string City { get; }

    public UserProfile(UserRow row)
    {
        Id = row.Id;
        Handle = row.Handle;
        Name = row.Name;
        City = row.City;
    }

    public override string ToString() => $"{Handle} ({Name}, {City})";
}

public sealed class SocialGraph
{
    readonly Dictionary<int, UserProfile> _profiles = new();
    readonly Dictionary<int, int[]> _friendIds = new();   // user id -> ids of their friends

    public int UserCount => _profiles.Count;

    public UserProfile Profile(int userId) => _profiles[userId];

    // A friend list is just numbers, so it can be a plain array handed out read-only.
    public ReadOnlySpan<int> FriendsOf(int userId) => _friendIds[userId];

    public static SocialGraph Load(GraphData data)
    {
        var graph = new SocialGraph();
        var lists = new Dictionary<int, List<int>>(data.Users.Length);
        foreach (var row in data.Users)
        {
            graph._profiles.Add(row.Id, new UserProfile(row));
            lists.Add(row.Id, new List<int>());
        }

        foreach (var friendship in data.Friendships)
        {
            lists[friendship.A].Add(friendship.B);
            lists[friendship.B].Add(friendship.A);
        }
        foreach (var (id, list) in lists)
            graph._friendIds.Add(id, list.ToArray());
        return graph;
    }
}
