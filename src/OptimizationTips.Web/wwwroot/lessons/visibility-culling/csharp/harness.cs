// The harness builds the level and flies the camera along a scripted path. It's identical for
// every level, so the timings compare like with like. Setup is not timed; Execute is.

// An axis-aligned rectangle in world pixels; y grows downwards.
public readonly record struct Rect(float X, float Y, float Width, float Height)
{
    public float Right => X + Width;
    public float Bottom => Y + Height;
    public bool Intersects(Rect other) =>
        X < other.Right && other.X < Right && Y < other.Bottom && other.Y < Bottom;
}

// The renderer draws layer 0 first. Within a layer, sprites whose feet (bottom edge) are higher
// up the screen are drawn first, so a tree in front of a house covers it. Ties are broken by Id
// so the order never flickers between frames.
public static class Layers
{
    public const int Decals = 0;   // puddles, grass, paths: flat on the ground
    public const int Objects = 1;  // trees, rocks, houses, fences: depth-sorted
    public const int Overhead = 2; // treetops and roofs that units walk under
    public const int Count = 3;
}

public sealed class Sprite
{
    public int Id { get; init; }
    public Rect Bounds { get; init; }
    public int Layer { get; init; }
    public string Texture { get; init; }
}

public sealed class Level
{
    // The scene is built once, when the level loads (behind the loading screen): not timed.
    public Scene Scene { get; init; }
    public Rect[] CameraPath { get; init; } // the view rectangle on each frame
}

public sealed record FlythroughReport(int Sprites, int Frames, long Drawn, int MostInOneFrame, uint Checksum);

public static class Harness
{
    public const int Frames = 300;           // a five-second camera move at 60 frames per second
    public const float MaxSpriteSize = 512;  // no sprite is wider or taller than this
    public const float ScreenWidth = 1920, ScreenHeight = 1080;

    // size = number of sprites in the level. The world grows with it (one sprite per 64 × 64 px
    // on average), so the screen always shows roughly the same number.
    public static Level Setup(int size)
    {
        var random = new Random(42);
        float worldSize = MathF.Round(MathF.Sqrt(size) * 64);
        string[] decals = ["puddle", "grass", "path", "flowers"];
        string[] props = ["tree", "rock", "bush", "fence", "crate"];

        // Towns and forests make the density uneven, like a real map.
        var clusters = new (float X, float Y)[Math.Max(4, size / 4000)];
        for (int i = 0; i < clusters.Length; i++)
            clusters[i] = (random.NextSingle() * worldSize, random.NextSingle() * worldSize);

        var sprites = new Sprite[size];
        for (int i = 0; i < size; i++)
        {
            float x, y;
            if (random.Next(3) == 0)
            {
                var c = clusters[random.Next(clusters.Length)];
                x = c.X + (random.NextSingle() - 0.5f) * 1500;
                y = c.Y + (random.NextSingle() - 0.5f) * 1500;
            }
            else
            {
                x = random.NextSingle() * worldSize;
                y = random.NextSingle() * worldSize;
            }

            int kind = random.Next(20);
            int layer;
            float w, h;
            string texture;
            if (kind < 8) { layer = Layers.Decals; w = random.Next(32, 129); h = random.Next(16, 65); texture = decals[random.Next(decals.Length)]; }
            else if (kind < 18) { layer = Layers.Objects; w = random.Next(24, 161); h = random.Next(32, 225); texture = props[random.Next(props.Length)]; }
            else if (kind < 19) { layer = Layers.Objects; w = random.Next(192, 513); h = random.Next(160, 385); texture = "house"; }
            else { layer = Layers.Overhead; w = random.Next(96, 321); h = random.Next(64, 257); texture = "canopy"; }

            // Whole pixels: sprites are placed on the pixel grid.
            x = Math.Clamp(MathF.Round(x), 0, worldSize - w);
            y = Math.Clamp(MathF.Round(y), 0, worldSize - h);
            sprites[i] = new Sprite { Id = i, Bounds = new Rect(x, y, w, h), Layer = layer, Texture = texture };
        }

        // The camera sweeps across the map, drifting up and down, zooming out to 0.6× and in to 1.4×.
        var path = new Rect[Frames];
        for (int f = 0; f < Frames; f++)
        {
            float t = f / (float)(Frames - 1);
            float zoom = 1f + 0.4f * MathF.Sin(t * MathF.PI * 3);
            float w = MathF.Round(ScreenWidth / zoom), h = MathF.Round(ScreenHeight / zoom);
            float cx = worldSize * (0.15f + 0.7f * t);
            float cy = worldSize * (0.5f + 0.3f * MathF.Sin(t * MathF.Tau));
            path[f] = new Rect(MathF.Round(cx - w / 2), MathF.Round(cy - h / 2), w, h);
        }

        return new Level { Scene = new Scene(sprites), CameraPath = path };
    }

    public static FlythroughReport Execute(Level level)
    {
        long drawn = 0;
        int most = 0;
        uint checksum = 2166136261;
        foreach (var view in level.CameraPath)
        {
            var drawList = level.Scene.BuildDrawList(view);

            // "Submit" the draw list: the order matters, so the checksum hashes it in order.
            for (int i = 0; i < drawList.Count; i++)
                checksum = (checksum ^ (uint)drawList[i].Id) * 16777619;
            drawn += drawList.Count;
            most = Math.Max(most, drawList.Count);
        }
        return new FlythroughReport(level.Scene.SpriteCount, Frames, drawn, most, checksum);
    }

    public static string Describe(FlythroughReport r) =>
        $"{r.Sprites} sprites, {r.Frames} frames: {r.Drawn} draws (average {r.Drawn / r.Frames} per frame, " +
        $"most {r.MostInOneFrame}), draw order checksum {r.Checksum:X8}";
}
