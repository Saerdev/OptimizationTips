using System.Numerics;

public static class Solution
{
    public static int[] CountAudiences(AudienceData data)
    {
        // User IDs run 1..UserCount, so user N can simply be bit N: one ulong holds 64 users.
        int wordCount = data.UserCount / 64 + 1;

        // One bitset per segment, built once. At 100,000 users each one is 12.5 KB.
        var bitsets = new ulong[data.Segments.Length][];
        for (int s = 0; s < bitsets.Length; s++)
        {
            var bits = new ulong[wordCount];
            foreach (int userId in data.Segments[s].UserIds)
                bits[userId / 64] |= 1UL << (userId % 64);
            bitsets[s] = bits;
        }

        var counts = new int[data.Campaigns.Length];
        var audience = new ulong[wordCount];
        for (int c = 0; c < data.Campaigns.Length; c++)
        {
            var segmentIndexes = data.Campaigns[c].SegmentIndexes;

            // AND the segments together, 64 users per instruction...
            bitsets[segmentIndexes[0]].CopyTo(audience, 0);
            for (int k = 1; k < segmentIndexes.Length; k++)
            {
                var bits = bitsets[segmentIndexes[k]];
                for (int w = 0; w < audience.Length; w++)
                    audience[w] &= bits[w];
            }

            // ...then count the bits that survived, 64 users per instruction again.
            int count = 0;
            for (int w = 0; w < audience.Length; w++)
                count += BitOperations.PopCount(audience[w]);
            counts[c] = count;
        }
        return counts;
    }
}
