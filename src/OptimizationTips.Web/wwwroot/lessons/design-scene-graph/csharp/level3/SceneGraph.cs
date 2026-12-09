// The scene graph as parallel arrays, stored depth-first: a node's slot comes before all of its
// descendants, and its whole subtree is the contiguous range of slots [slot, End[slot]).
public sealed class Scene
{
    public readonly int Count;
    public readonly int[] Parent;   // parent slot, or -1 for the root; always smaller than the node's own slot
    public readonly int[] End;      // one past the last slot of the node's subtree
    public readonly Vec2[] Position;
    public readonly float[] Rotation;
    public readonly float[] Scale;
    public readonly Transform2D[] Local;
    public readonly Transform2D[] World;
    readonly int[] slotOf;          // level-file index -> slot
    readonly bool[] dirty;          // the node's own transform changed since the last update
    readonly List<int> dirtySlots = new();

    Scene(int count)
    {
        Count = count;
        Parent = new int[count];
        End = new int[count];
        Position = new Vec2[count];
        Rotation = new float[count];
        Scale = new float[count];
        Local = new Transform2D[count];
        World = new Transform2D[count];
        slotOf = new int[count];
        dirty = new bool[count];
    }

    public static Scene Load(NodeSpec[] specs)
    {
        int n = specs.Length;
        var scene = new Scene(n);

        // Children of every node as one flat array (first child of i at childStart[i]).
        var childStart = new int[n + 1];
        foreach (var spec in specs)
            if (spec.Parent >= 0) childStart[spec.Parent + 1]++;
        for (int i = 0; i < n; i++) childStart[i + 1] += childStart[i];
        var children = new int[n];
        var fill = (int[])childStart.Clone();
        for (int i = 0; i < n; i++)
            if (specs[i].Parent >= 0) children[fill[specs[i].Parent]++] = i;

        // Depth-first order: pop a node, give it the next slot, push its children.
        var stack = new Stack<int>();
        stack.Push(Array.FindIndex(specs, s => s.Parent < 0));
        int next = 0;
        while (stack.Count > 0)
        {
            int node = stack.Pop();
            int slot = next++;
            var spec = specs[node];
            scene.slotOf[node] = slot;
            scene.Parent[slot] = spec.Parent < 0 ? -1 : scene.slotOf[spec.Parent];
            scene.Position[slot] = spec.Position;
            scene.Rotation[slot] = spec.Rotation;
            scene.Scale[slot] = spec.Scale;
            scene.dirty[slot] = true;
            for (int c = childStart[node + 1] - 1; c >= childStart[node]; c--)
                stack.Push(children[c]);
        }

        // Subtree sizes, children before parents (a reverse pass), then the end of each range.
        var size = new int[n];
        for (int s = n - 1; s >= 0; s--)
        {
            size[s] += 1;
            if (scene.Parent[s] >= 0) size[scene.Parent[s]] += size[s];
        }
        for (int s = 0; s < n; s++) scene.End[s] = s + size[s];

        scene.dirtySlots.Add(0); // the first update computes everything
        return scene;
    }

    public int SlotOf(int nodeIndex) => slotOf[nodeIndex];

    public void SetPose(int slot, Vec2 position, float rotation)
    {
        Position[slot] = position;
        Rotation[slot] = rotation;
        if (!dirty[slot])
        {
            dirty[slot] = true;
            dirtySlots.Add(slot);
        }
    }

    public void UpdateTransforms()
    {
        int[] parent = Parent;
        Transform2D[] local = Local, world = World;

        // Everything below a moved node moves with it, and that's a contiguous range of slots.
        // Walk the moved ranges front to back; a dirty node inside a range we've done is covered.
        dirtySlots.Sort();
        int done = 0;
        foreach (int start in dirtySlots)
        {
            if (start < done) continue;
            int end = End[start];
            for (int i = start; i < end; i++)
            {
                if (dirty[i])
                {
                    local[i] = BuildLocal(i);
                    dirty[i] = false;
                }
                int p = parent[i];
                world[i] = local[i] * (p < 0 ? Transform2D.Identity : world[p]);
            }
            done = end;
        }
        dirtySlots.Clear();
    }

    Transform2D BuildLocal(int i) =>
        Transform2D.CreateScale(Scale[i]) * Transform2D.CreateRotation(Rotation[i]) * Transform2D.CreateTranslation(Position[i]);
}
