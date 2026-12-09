// The harness builds the level (not timed) and calls Game.Run (timed). It's identical for every
// level, so the timings compare like with like.

// A plain 2D point.
public struct Vec2
{
    public float X, Y;

    public Vec2(float x, float y) { X = x; Y = y; }
}

// A 2D affine transform, laid out like most engines' 3x2 matrix (row vectors: a point p maps to
// (p.X * M11 + p.Y * M21 + M31, p.X * M12 + p.Y * M22 + M32)). A * B means "A, then B".
public struct Transform2D
{
    public float M11, M12, M21, M22, M31, M32;

    public static Transform2D Identity => new() { M11 = 1, M22 = 1 };

    public static Transform2D CreateScale(float scale) => new() { M11 = scale, M22 = scale };

    public static Transform2D CreateRotation(float radians)
    {
        float c = MathF.Cos(radians), s = MathF.Sin(radians);
        return new() { M11 = c, M12 = s, M21 = -s, M22 = c };
    }

    public static Transform2D CreateTranslation(Vec2 position) =>
        new() { M11 = 1, M22 = 1, M31 = position.X, M32 = position.Y };

    public static Transform2D operator *(Transform2D a, Transform2D b) => new()
    {
        M11 = a.M11 * b.M11 + a.M12 * b.M21,
        M12 = a.M11 * b.M12 + a.M12 * b.M22,
        M21 = a.M21 * b.M11 + a.M22 * b.M21,
        M22 = a.M21 * b.M12 + a.M22 * b.M22,
        M31 = a.M31 * b.M11 + a.M32 * b.M21 + b.M31,
        M32 = a.M31 * b.M12 + a.M32 * b.M22 + b.M32,
    };
}

// One node as the level file stores it: its parent and its transform relative to that parent.
// Parent is -1 for the root. The level file always lists a parent before its children.
public readonly record struct NodeSpec(int Parent, Vec2 Position, float Rotation, float Scale);

public enum Motion { Drive, Spin, Swing }

// An animation clip bound to one node. The animation system (Harness.Pose) turns it into the
// node's local position and rotation for a given frame.
public readonly record struct Animation(int Node, Motion Motion, float Speed, float Amount);

public sealed class SceneInput
{
    public NodeSpec[] Nodes { get; init; }
    public Animation[] Animations { get; init; }
}

public sealed class SceneReport
{
    public int Nodes { get; set; }
    public int Animated { get; set; }
    public long Checksum { get; set; } // rounded world positions of every node, every 20th frame
}

public static class Harness
{
    public const int Frames = 120;       // 2 seconds at 60 frames per second
    public const int SampleEvery = 20;   // the checksum reads every world position on frames 19, 39, ...
    public const float Dt = 1f / 60f;

    // The animation system: the local pose of an animated node at a given frame.
    public static void Pose(in NodeSpec rest, in Animation clip, int frame, out Vec2 position, out float rotation)
    {
        float t = frame * Dt;
        position = rest.Position;
        rotation = rest.Rotation;
        switch (clip.Motion)
        {
            case Motion.Drive: position = new Vec2(rest.Position.X + clip.Speed * t, rest.Position.Y); break;
            case Motion.Spin: rotation = rest.Rotation + clip.Speed * t; break;
            case Motion.Swing: rotation = rest.Rotation + clip.Amount * MathF.Sin(clip.Speed * t); break;
        }
    }

    // size = roughly the number of nodes in the level. Most of them are buildings and the props on
    // them, which never move. A few rooftop fans spin, people walk, and cars drive with passengers.
    public static SceneInput Setup(int size)
    {
        var random = new Random(42);
        var nodes = new List<NodeSpec>();
        var clips = new List<Animation>();

        int Add(int parent, float x, float y, float rotation = 0f, float scale = 1f)
        {
            nodes.Add(new NodeSpec(parent, new Vec2(x, y), rotation, scale));
            return nodes.Count - 1;
        }

        // hips, spine, head, two arms and two legs (two bones each): 11 nodes.
        void Skeleton(int parent, bool walking)
        {
            int hips = Add(parent, 0, 0);
            int spine = Add(hips, 0, -10);
            Add(spine, 0, -12);
            for (int side = -1; side <= 1; side += 2)
            {
                int upperArm = Add(spine, 5 * side, -8);
                Add(upperArm, 0, 8);
                int thigh = Add(hips, 3 * side, 0);
                Add(thigh, 0, 10);
                if (walking)
                {
                    clips.Add(new Animation(upperArm, Motion.Swing, 6f, 0.5f * side));
                    clips.Add(new Animation(thigh, Motion.Swing, 6f, -0.6f * side));
                }
            }
        }

        Add(-1, 0, 0); // the world root

        int cars = Math.Max(1, size / 5000);
        int walkers = Math.Max(1, size / 4000);
        int staticBudget = size - cars * 30 - walkers * 12;

        for (int building = 0; nodes.Count < staticBudget; building++)
        {
            int b = Add(0, random.Next(0, 20000), random.Next(0, 20000), random.Next(4) * MathF.PI / 2);
            int floors = random.Next(3, 7);
            for (int f = 0; f < floors; f++)
            {
                int floor = Add(b, 0, -40f * f);
                int props = random.Next(2, 6);
                for (int p = 0; p < props; p++)
                {
                    int prop = Add(floor, random.Next(-30, 31), random.Next(-15, 16),
                        random.NextSingle() * 0.2f - 0.1f, 0.5f + random.NextSingle());
                    if (random.Next(100) < 45)
                        for (int k = random.Next(1, 3); k > 0; k--)
                            Add(prop, random.Next(-5, 6), random.Next(-5, 6));
                }
            }
            if (building % 25 == 0)
            {
                int fan = Add(b, 0, -40f * floors - 10);
                clips.Add(new Animation(fan, Motion.Spin, 4f + random.NextSingle() * 4f, 0));
                for (int blade = 0; blade < 3; blade++)
                    Add(fan, 8, 0, blade * MathF.Tau / 3);
            }
        }

        for (int c = 0; c < cars; c++)
        {
            int car = Add(0, random.Next(0, 20000), random.Next(0, 20000));
            clips.Add(new Animation(car, Motion.Drive, 200f + random.NextSingle() * 200f, 0));
            int body = Add(car, 0, -6);
            for (int w = 0; w < 4; w++)
            {
                int wheel = Add(car, w < 2 ? -20 : 20, w % 2 == 0 ? -10 : 10);
                clips.Add(new Animation(wheel, Motion.Spin, 20f, 0));
            }
            for (int seat = 0; seat < 2; seat++)
                Skeleton(Add(body, seat == 0 ? -8 : 8, 0), walking: false);
        }

        for (int w = 0; w < walkers; w++)
        {
            int person = Add(0, random.Next(0, 20000), random.Next(0, 20000));
            clips.Add(new Animation(person, Motion.Drive, 40f + random.NextSingle() * 40f, 0));
            Skeleton(person, walking: true);
        }

        return new SceneInput { Nodes = nodes.ToArray(), Animations = clips.ToArray() };
    }

    public static SceneReport Execute(SceneInput input) => Game.Run(input);

    public static string Describe(SceneReport report) =>
        $"{Frames} frames, {report.Nodes} nodes, {report.Animated} animated, checksum {report.Checksum}";
}
