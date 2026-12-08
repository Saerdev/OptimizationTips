public static class Solution
{
    public static int[] CountAudiences(AudienceData data)
    {
        // Build every segment's HashSet once, and share them between all the campaigns.
        var members = new HashSet<int>[data.Segments.Length];
        for (int s = 0; s < members.Length; s++)
            members[s] = new HashSet<int>(data.Segments[s].UserIds);

        var counts = new int[data.Campaigns.Length];
        for (int c = 0; c < data.Campaigns.Length; c++)
        {
            // Smallest segment first: the audience can't be bigger than that, so it's all we walk.
            var sets = data.Campaigns[c].SegmentIndexes
                .Select(index => members[index])
                .OrderBy(set => set.Count)
                .ToArray();

            int count = 0;
            foreach (int userId in sets[0])
            {
                bool inAll = true;
                for (int k = 1; k < sets.Length; k++)
                {
                    if (!sets[k].Contains(userId))
                    {
                        inAll = false;
                        break;
                    }
                }
                if (inAll) count++;
            }
            counts[c] = count;
        }
        return counts;
    }
}
