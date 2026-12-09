// The social graph as objects: every user holds direct references to their friends.

public sealed class User
{
    readonly List<User> _friends = new();

    public int Id { get; }
    public string Handle { get; }
    public string Name { get; }
    public string City { get; }

    // Read-only to the outside world: only the graph adds friendships.
    public IReadOnlyCollection<User> Friends => _friends;

    public User(UserRow row)
    {
        Id = row.Id;
        Handle = row.Handle;
        Name = row.Name;
        City = row.City;
    }

    internal void AddFriend(User friend) => _friends.Add(friend);

    // Entity equality: two User objects are the same user if they have the same id.
    public override bool Equals(object obj) => obj is User other && other.Id == Id;
    public override int GetHashCode() => Id.GetHashCode();

    public override string ToString() => $"{Handle} ({Name}, {City})";
}

public sealed class SocialGraph
{
    readonly Dictionary<int, User> _usersById = new();

    public int UserCount => _usersById.Count;

    public User Find(int userId) => _usersById[userId];

    public static SocialGraph Load(GraphData data)
    {
        var graph = new SocialGraph();
        foreach (var row in data.Users)
            graph._usersById.Add(row.Id, new User(row));

        foreach (var friendship in data.Friendships)
        {
            var a = graph._usersById[friendship.A];
            var b = graph._usersById[friendship.B];
            a.AddFriend(b);
            b.AddFriend(a);
        }
        return graph;
    }
}
