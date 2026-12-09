// A node in the scene graph: a transform relative to its parent, and a list of children.
// Move a car and everything parented to it (wheels, seats, passengers) moves with it.
public class SceneNode
{
    public SceneNode Parent { get; private set; }
    public List<SceneNode> Children { get; } = new();

    // The local transform, relative to the parent.
    public Vec2 Position { get; set; }
    public float Rotation { get; set; }
    public float Scale { get; set; } = 1f;

    // Where the node ends up in the world: what rendering, physics and audio read.
    public Transform2D World { get; private set; } = Transform2D.Identity;

    public Transform2D LocalMatrix =>
        Transform2D.CreateScale(Scale) * Transform2D.CreateRotation(Rotation) * Transform2D.CreateTranslation(Position);

    public void AddChild(SceneNode child)
    {
        child.Parent = this;
        Children.Add(child);
    }

    // World = the local transform followed by the parent's world transform. Then the children.
    public void UpdateWorld(Transform2D parentWorld)
    {
        World = LocalMatrix * parentWorld;
        foreach (var child in Children)
            child.UpdateWorld(World);
    }
}

public sealed class Scene
{
    public SceneNode Root { get; }
    public List<SceneNode> Nodes { get; } = new(); // in level-file order, so clips can find their node

    Scene(SceneNode root) => Root = root;

    public static Scene Load(NodeSpec[] specs)
    {
        Scene scene = null;
        foreach (var spec in specs)
        {
            var node = new SceneNode { Position = spec.Position, Rotation = spec.Rotation, Scale = spec.Scale };
            if (spec.Parent < 0) scene = new Scene(node);
            else scene.Nodes[spec.Parent].AddChild(node);
            scene.Nodes.Add(node);
        }
        return scene;
    }

    // Once per frame, after animation and before anything reads a world transform.
    public void UpdateTransforms() => Root.UpdateWorld(Transform2D.Identity);
}
