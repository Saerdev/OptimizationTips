public static class Solution
{
    public static int[] CountAudiences(AudienceData data)
    {
        // User IDs run 1..UserCount, so an ID can be an array index:
        // isMember[s][userId] is true when that user is in segment s.
        var isMember = new bool[data.Segments.Length][];
        for (int s = 0; s < isMember.Length; s++)
        {
            var flags = new bool[data.UserCount + 1];
            foreach (int userId in data.Segments[s].UserIds)
                flags[userId] = true;
            isMember[s] = flags;
        }

        var counts = new int[data.Campaigns.Length];
        for (int c = 0; c < data.Campaigns.Length; c++)
        {
            // Still walk the smallest segment, but each check is now an array read, not a hash lookup.
            var segmentIndexes = data.Campaigns[c].SegmentIndexes
                .OrderBy(index => data.Segments[index].UserIds.Length)
                .ToArray();
            var smallest = data.Segments[segmentIndexes[0]].UserIds;

            int count = 0;
            foreach (int userId in smallest)
            {
                bool inAll = true;
                for (int k = 1; k < segmentIndexes.Length; k++)
                {
                    if (!isMember[segmentIndexes[k]][userId])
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
