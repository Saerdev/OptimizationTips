// The harness builds the social graph, loads it into your SocialGraph (not timed), then times
// Suggestions.Compute: the nightly "people you may know" job. It's identical for every level.

public readonly record struct UserRow(int Id, string Handle, string Name, string City);
public readonly record struct Friendship(int A, int B);   // undirected: A is a friend of B and B of A

public sealed record GraphData(UserRow[] Users, Friendship[] Friendships);

// The graph (built by the level's own SocialGraph.Load) and the users to compute suggestions for.
public sealed record SuggestionInput(SocialGraph Graph, int[] QueryUserIds);

// Up to 5 suggestions for one user: people who aren't friends yet, ranked by mutual friends
// (most first), ties broken by the lower user id.
public readonly record struct Suggestion(int UserId, int MutualFriends);
public sealed record UserSuggestions(int UserId, Suggestion[] Top);

public static class Rules
{
    public const int MaxSuggestions = 5;

    // True if (count, id) ranks above (otherCount, otherId).
    public static bool RanksAbove(int count, int id, int otherCount, int otherId) =>
        count > otherCount || (count == otherCount && id < otherId);

    // Keeps the best MaxSuggestions candidates in `top` (sorted, best first). Returns the new length.
    // The common case (doesn't make the list) is a small inlined check.
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public static int Offer(Suggestion[] top, int length, int id, int count)
    {
        if (length == MaxSuggestions && !RanksAbove(count, id, top[length - 1].MutualFriends, top[length - 1].UserId))
            return length;
        return Insert(top, length, id, count);
    }

    static int Insert(Suggestion[] top, int length, int id, int count)
    {
        int i = Math.Min(length, MaxSuggestions - 1);
        while (i > 0 && RanksAbove(count, id, top[i - 1].MutualFriends, top[i - 1].UserId))
        {
            top[i] = top[i - 1];
            i--;
        }
        top[i] = new Suggestion(id, count);
        return Math.Min(length + 1, MaxSuggestions);
    }
}

public static class Harness
{
    static readonly string[] First = ["ana", "ben", "chloe", "dev", "emre", "fatima", "gus", "hana", "ivan", "jade",
        "kofi", "lena", "mateo", "nora", "omar", "priya", "quinn", "rosa", "sam", "tariq"];
    static readonly string[] Cities = ["Lisbon", "Berlin", "Austin", "Osaka", "Lagos", "Lyon", "Pune", "Oslo"];

    // size = users. People mostly befriend others in their own community (a school, a workplace:
    // ~100 people), plus some friends anywhere: about 34 friends each. Suggestions are computed
    // for one user in twenty.
    public static SuggestionInput Setup(int size)
    {
        var random = new Random(42);
        var users = new UserRow[size];
        for (int i = 0; i < size; i++)
        {
            string first = First[random.Next(First.Length)];
            users[i] = new UserRow(10_000 + i, $"@{first}.{random.Next(1_000_000):D6}", $"{char.ToUpperInvariant(first[0])}{first[1..]} {(char)('A' + random.Next(26))}.", Cities[random.Next(Cities.Length)]);
        }

        var seen = new HashSet<long>();
        var friendships = new List<Friendship>(size * 12);
        const int Community = 100;
        for (int i = 0; i < size; i++)
        {
            int wanted = 10 + random.Next(21); // each user starts 10-30 friendships
            for (int k = 0; k < wanted; k++)
            {
                int other = random.Next(10) == 0
                    ? random.Next(size)
                    : Math.Clamp(i / Community * Community + random.Next(Community), 0, size - 1);
                if (other == i)
                    continue;
                long key = (long)Math.Min(i, other) * size + Math.Max(i, other);
                if (seen.Add(key))
                    friendships.Add(new Friendship(users[i].Id, users[other].Id));
            }
        }
        // Friendships arrive in the order people made them, not grouped by user.
        var edges = friendships.ToArray();
        random.Shuffle(edges);

        var queries = new int[size / 20];
        for (int q = 0; q < queries.Length; q++)
            queries[q] = users[random.Next(size)].Id;

        // Loading is the level's own code: it builds the graph the way its design wants it.
        return new SuggestionInput(SocialGraph.Load(new GraphData(users, edges)), queries);
    }

    public static List<UserSuggestions> Execute(SuggestionInput input) => Suggestions.Compute(input.Graph, input.QueryUserIds);

    public static string Describe(List<UserSuggestions> results)
    {
        long suggestions = 0, mutual = 0, checksum = 0;
        foreach (var r in results)
        {
            for (int i = 0; i < r.Top.Length; i++)
            {
                suggestions++;
                mutual += r.Top[i].MutualFriends;
                checksum += (long)r.Top[i].UserId * (i + 1) * (r.UserId % 13 + 1) + r.Top[i].MutualFriends;
            }
        }
        return $"{results.Count} users, {suggestions} suggestions, {mutual} mutual friends in total, checksum {checksum}";
    }
}
