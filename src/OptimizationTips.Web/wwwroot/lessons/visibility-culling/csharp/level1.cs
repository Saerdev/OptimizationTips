// Everything the renderer needs to know about the level.
public sealed class Scene
{
    readonly Sprite[] sprites;

    public Scene(Sprite[] sprites) => this.sprites = sprites;

    public int SpriteCount => sprites.Length;

    // Called once per frame: which sprites are on screen, in the order they must be drawn.
    public IReadOnlyList<Sprite> BuildDrawList(Rect view) =>
        sprites
            .Where(s => s.Bounds.Intersects(view))
            .OrderBy(s => s.Layer)
            .ThenBy(s => s.Bounds.Bottom)
            .ThenBy(s => s.Id)
            .ToList();
}
