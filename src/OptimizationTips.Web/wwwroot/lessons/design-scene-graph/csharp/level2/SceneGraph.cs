// The same scene graph, but a node keeps its matrices and only recomputes them when something
// changed: its own transform (every setter marks it dirty) or its parent's world transform.
public class SceneNode
{
    Vec2 position;
    float rotation;
    float scale = 1f;
    Transform2D local = Transform2D.Identity;
    bool dirty = true; // the local transform changed since the last update

    public SceneNode Parent { get; private set; }
    public List<SceneNode> Children { get; } = new();

    public Vec2 Position { get => position; set { position = value; dirty = true; } }
    public float Rotation { get => rotation; set { rotation = value; dirty = true; } }
    public float Scale { get => scale; set { scale = value; dirty = true; } }

    public Transform2D World { get; private set; } = Transform2D.Identity;

    public void AddChild(SceneNode child)
    {
        child.Parent = this;
        Children.Add(child);
    }

    // parentMoved: the parent's world matrix changed this frame, so ours has to follow.
    public void UpdateWorld(Transform2D parentWorld, bool parentMoved)
    {
        bool moved = dirty | parentMoved;
        if (dirty)
        {
            local = Transform2D.CreateScale(scale) * Transform2D.CreateRotation(rotation) * Transform2D.CreateTranslation(position);
            dirty = false;
        }
        if (moved)
            World = local * parentWorld;
        foreach (var child in Children)
            child.UpdateWorld(World, moved);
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

    // Once per frame. The root has no parent, so nothing "moved" above it.
    public void UpdateTransforms() => Root.UpdateWorld(Transform2D.Identity, false);
}
