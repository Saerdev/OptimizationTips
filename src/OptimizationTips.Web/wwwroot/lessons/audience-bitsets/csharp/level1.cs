public static class Solution
{
    public static int[] CountAudiences(AudienceData data)
    {
        var counts = new int[data.Campaigns.Length];
        for (int c = 0; c < data.Campaigns.Length; c++)
        {
            var segmentIndexes = data.Campaigns[c].SegmentIndexes;

            // Start with the first segment and keep only the users who are also in each of the others.
            IEnumerable<int> audience = data.Segments[segmentIndexes[0]].UserIds;
            foreach (int index in segmentIndexes.Skip(1))
                audience = audience.Intersect(data.Segments[index].UserIds);

            counts[c] = audience.Count();
        }
        return counts;
    }
}
