// Users are numbered 0..n-1 ("handles"). Everything about a user lives at that index in an array,
// and all friend lists share one array (compressed sparse row: offsets + targets).

public sealed class SocialGraph
{
    readonly UserRow[] _profiles;              // handle -> profile
    readonly Dictionary<int, int> _handleOf;   // user id -> handle, only used at the edges

    SocialGraph(UserRow[] profiles, int[] ids, Dictionary<int, int> handleOf, int[] offsets, int[] targets)
    {
        _profiles = profiles;
        Ids = ids;
        _handleOf = handleOf;
        Offsets = offsets;
        Targets = targets;
    }

    // The columns the hot loop reads. Friends of h are Targets[Offsets[h] .. Offsets[h + 1]].
    public int[] Offsets { get; }              // n + 1 entries
    public int[] Targets { get; }              // friend handles, grouped by user (2 per friendship)
    public int[] Ids { get; }                  // handle -> user id

    public int UserCount => _profiles.Length;

    public int HandleOf(int userId) => _handleOf[userId];

    public UserRow Profile(int handle) => _profiles[handle];

    public static SocialGraph Load(GraphData data)
    {
        int n = data.Users.Length;
        var profiles = new UserRow[n];
        var ids = new int[n];
        var handleOf = new Dictionary<int, int>(n);
        for (int h = 0; h < n; h++)
        {
            profiles[h] = data.Users[h];
            ids[h] = data.Users[h].Id;
            handleOf.Add(data.Users[h].Id, h);
        }

        // Translate each friendship to handles once, and count each user's friends.
        var ends = new (int A, int B)[data.Friendships.Length];
        var offsets = new int[n + 1];
        for (int i = 0; i < ends.Length; i++)
        {
            int a = handleOf[data.Friendships[i].A], b = handleOf[data.Friendships[i].B];
            ends[i] = (a, b);
            offsets[a + 1]++;
            offsets[b + 1]++;
        }
        for (int h = 0; h < n; h++)
            offsets[h + 1] += offsets[h];

        // Drop each friend into its user's slice.
        var targets = new int[offsets[n]];
        var next = offsets[..n];
        foreach (var (a, b) in ends)
        {
            targets[next[a]++] = b;
            targets[next[b]++] = a;
        }
        return new SocialGraph(profiles, ids, handleOf, offsets, targets);
    }
}
