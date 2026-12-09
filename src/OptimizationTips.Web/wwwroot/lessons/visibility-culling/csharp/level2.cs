// Everything the renderer needs to know about the level.
public sealed class Scene
{
    // The world is cut into square chunks. Each sprite is filed under the chunk that holds its
    // top-left corner, once, when the level loads: the scenery never moves.
    const float ChunkSize = 512;

    readonly Sprite[] sprites;
    readonly List<Sprite>[] chunks;
    readonly int columns, rows;

    public Scene(Sprite[] sprites)
    {
        this.sprites = sprites;
        float worldRight = 0, worldBottom = 0;
        foreach (var s in sprites)
        {
            worldRight = Math.Max(worldRight, s.Bounds.Right);
            worldBottom = Math.Max(worldBottom, s.Bounds.Bottom);
        }
        columns = (int)(worldRight / ChunkSize) + 1;
        rows = (int)(worldBottom / ChunkSize) + 1;

        chunks = new List<Sprite>[columns * rows];
        for (int i = 0; i < chunks.Length; i++) chunks[i] = new List<Sprite>();
        foreach (var s in sprites)
            chunks[ChunkRow(s.Bounds.Y) * columns + ChunkColumn(s.Bounds.X)].Add(s);
    }

    public int SpriteCount => sprites.Length;

    int ChunkColumn(float x) => Math.Clamp((int)(x / ChunkSize), 0, columns - 1);
    int ChunkRow(float y) => Math.Clamp((int)(y / ChunkSize), 0, rows - 1);

    public IReadOnlyList<Sprite> BuildDrawList(Rect view)
    {
        // A sprite that overlaps the view starts at most MaxSpriteSize to the left of it (or above
        // it), so only the chunks from there to the view's far edge can hold one.
        int firstColumn = ChunkColumn(view.X - Harness.MaxSpriteSize), lastColumn = ChunkColumn(view.Right);
        int firstRow = ChunkRow(view.Y - Harness.MaxSpriteSize), lastRow = ChunkRow(view.Bottom);

        var visible = new List<Sprite>();
        for (int row = firstRow; row <= lastRow; row++)
        {
            for (int column = firstColumn; column <= lastColumn; column++)
            {
                foreach (var s in chunks[row * columns + column])
                    if (s.Bounds.Intersects(view)) visible.Add(s);
            }
        }

        return visible
            .OrderBy(s => s.Layer)
            .ThenBy(s => s.Bounds.Bottom)
            .ThenBy(s => s.Id)
            .ToList();
    }
}
