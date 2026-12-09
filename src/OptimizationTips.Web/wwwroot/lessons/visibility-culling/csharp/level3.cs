using System.Numerics;

// Everything the renderer needs to know about the level.
public sealed class Scene
{
    const float ChunkSize = 512;

    // Loaded once. The scenery never moves, so its draw order never changes either: sort it
    // once, here, and give every sprite its rank (its position in that order).
    readonly Sprite[] byRank;

    // The chunks, flattened: chunk c's entries are chunkStart[c] .. chunkStart[c + 1] - 1, and
    // chunks are stored row by row, so the chunks of one row of the view are one range.
    // Each entry has its sprite's rank and bounds right there, in a plain array.
    readonly int[] chunkStart;
    readonly int[] entryRank;
    readonly float[] entryLeft, entryTop, entryRight, entryBottom;
    readonly int columns, rows;

    // Reused every frame: one bit per rank ("visible this frame"), and the draw list itself.
    readonly ulong[] visibleBits;
    readonly List<Sprite> drawList = new();

    public Scene(Sprite[] sprites)
    {
        byRank = (Sprite[])sprites.Clone();
        Array.Sort(byRank, (a, b) =>
            a.Layer != b.Layer ? a.Layer.CompareTo(b.Layer)
            : a.Bounds.Bottom != b.Bounds.Bottom ? a.Bounds.Bottom.CompareTo(b.Bounds.Bottom)
            : a.Id.CompareTo(b.Id));

        float worldRight = 0, worldBottom = 0;
        foreach (var s in sprites)
        {
            worldRight = Math.Max(worldRight, s.Bounds.Right);
            worldBottom = Math.Max(worldBottom, s.Bounds.Bottom);
        }
        columns = (int)(worldRight / ChunkSize) + 1;
        rows = (int)(worldBottom / ChunkSize) + 1;

        // A counting sort of the sprites into their chunks.
        chunkStart = new int[columns * rows + 1];
        foreach (var s in byRank) chunkStart[ChunkOf(s) + 1]++;
        for (int c = 0; c < columns * rows; c++) chunkStart[c + 1] += chunkStart[c];

        int n = byRank.Length;
        entryRank = new int[n];
        entryLeft = new float[n]; entryTop = new float[n]; entryRight = new float[n]; entryBottom = new float[n];
        var next = (int[])chunkStart.Clone();
        for (int rank = 0; rank < n; rank++)
        {
            var b = byRank[rank].Bounds;
            int e = next[ChunkOf(byRank[rank])]++;
            entryRank[e] = rank;
            entryLeft[e] = b.X; entryTop[e] = b.Y; entryRight[e] = b.Right; entryBottom[e] = b.Bottom;
        }

        visibleBits = new ulong[(n + 63) / 64];
    }

    public int SpriteCount => byRank.Length;

    int ChunkOf(Sprite s) => ChunkRow(s.Bounds.Y) * columns + ChunkColumn(s.Bounds.X);
    int ChunkColumn(float x) => Math.Clamp((int)(x / ChunkSize), 0, columns - 1);
    int ChunkRow(float y) => Math.Clamp((int)(y / ChunkSize), 0, rows - 1);

    public IReadOnlyList<Sprite> BuildDrawList(Rect view)
    {
        int firstColumn = ChunkColumn(view.X - Harness.MaxSpriteSize), lastColumn = ChunkColumn(view.Right);
        int firstRow = ChunkRow(view.Y - Harness.MaxSpriteSize), lastRow = ChunkRow(view.Bottom);
        float left = view.X, top = view.Y, right = view.Right, bottom = view.Bottom;

        // 1. Cull: mark the rank of every visible sprite. No list, no sort.
        int lowWord = visibleBits.Length, highWord = -1;
        for (int row = firstRow; row <= lastRow; row++)
        {
            int end = chunkStart[row * columns + lastColumn + 1];
            for (int e = chunkStart[row * columns + firstColumn]; e < end; e++)
            {
                // The same test as Rect.Intersects.
                if (entryLeft[e] < right && left < entryRight[e] && entryTop[e] < bottom && top < entryBottom[e])
                {
                    int rank = entryRank[e];
                    visibleBits[rank >> 6] |= 1UL << rank;
                    lowWord = Math.Min(lowWord, rank >> 6);
                    highWord = Math.Max(highWord, rank >> 6);
                }
            }
        }

        // 2. Read the bits from low to high: that's the draw order already. Clear them as we go.
        drawList.Clear();
        for (int w = lowWord; w <= highWord; w++)
        {
            ulong bits = visibleBits[w];
            if (bits == 0) continue;
            visibleBits[w] = 0;
            do
            {
                drawList.Add(byRank[(w << 6) + BitOperations.TrailingZeroCount(bits)]);
                bits &= bits - 1; // clear the lowest set bit
            } while (bits != 0);
        }
        return drawList;
    }
}
