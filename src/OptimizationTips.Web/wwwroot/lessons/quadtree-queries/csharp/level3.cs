public static class Solution
{
    // A node splits into four quadrants once it holds more than LeafSize units. Where the map is
    // empty the tree stays shallow; in the melee it goes as deep as it needs to.
    const int LeafSize = 32;
    const int MaxDepth = 16; // stops units standing on the very same spot from splitting forever

    struct Node
    {
        public float MinX, MinY, MaxX, MaxY; // the tight box around the units in this node
        public int Start, End;               // its units: Start .. End - 1 in the tree's arrays
        public int FirstChild;               // -1 for a leaf; otherwise 4 children from here
    }

    // One tree per team, rebuilt every frame into arrays that are reused.
    sealed class QuadTree
    {
        public float[] X = [], Y = [];
        public int[] Id = [];
        public Node[] Nodes = new Node[256];
        public int NodeCount;
    }

    static readonly QuadTree[] trees = [new QuadTree(), new QuadTree()];

    public static void FindTargets(Unit[] units, int[] targets)
    {
        Build(trees[0], units, 0);
        Build(trees[1], units, 1);

        const float range2 = Harness.AggroRadius * Harness.AggroRadius;
        for (int i = 0; i < units.Length; i++)
        {
            int best = int.MaxValue;
            float bestDistance2 = range2;
            Nearest(trees[1 - units[i].Team], units[i].X, units[i].Y, ref best, ref bestDistance2);
            targets[i] = best == int.MaxValue ? -1 : best;
        }
    }

    // ---- Building ----

    static void Build(QuadTree tree, Unit[] units, int team)
    {
        int count = 0;
        foreach (var u in units) if (u.Team == team) count++;
        if (tree.X.Length < count)
        {
            tree.X = new float[count];
            tree.Y = new float[count];
            tree.Id = new int[count];
        }
        count = 0;
        for (int i = 0; i < units.Length; i++)
        {
            if (units[i].Team != team) continue;
            tree.X[count] = units[i].X;
            tree.Y[count] = units[i].Y;
            tree.Id[count] = i;
            count++;
        }

        tree.NodeCount = 1;
        BuildNode(tree, 0, 0, 0, Harness.MapSize, 0, count, 0);
    }

    // Fills in node `index`, which covers the square (x, y, size) and the units start .. end - 1.
    static void BuildNode(QuadTree tree, int index, float x, float y, float size, int start, int end, int depth)
    {
        float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
        for (int k = start; k < end; k++)
        {
            minX = Math.Min(minX, tree.X[k]); maxX = Math.Max(maxX, tree.X[k]);
            minY = Math.Min(minY, tree.Y[k]); maxY = Math.Max(maxY, tree.Y[k]);
        }
        tree.Nodes[index] = new Node { MinX = minX, MinY = minY, MaxX = maxX, MaxY = maxY, Start = start, End = end, FirstChild = -1 };
        if (end - start <= LeafSize || depth == MaxDepth) return;

        // Split the units into the four quadrants, in place: top/bottom first, then left/right.
        float half = size / 2, midX = x + half, midY = y + half;
        int middle = Partition(tree, start, end, midY, vertical: true);
        int topSplit = Partition(tree, start, middle, midX, vertical: false);
        int bottomSplit = Partition(tree, middle, end, midX, vertical: false);

        if (tree.NodeCount + 4 > tree.Nodes.Length) Array.Resize(ref tree.Nodes, tree.Nodes.Length * 2);
        int first = tree.NodeCount;
        tree.NodeCount += 4;
        tree.Nodes[index].FirstChild = first;

        BuildNode(tree, first, x, y, half, start, topSplit, depth + 1);
        BuildNode(tree, first + 1, midX, y, half, topSplit, middle, depth + 1);
        BuildNode(tree, first + 2, x, midY, half, middle, bottomSplit, depth + 1);
        BuildNode(tree, first + 3, midX, midY, half, bottomSplit, end, depth + 1);
    }

    // Moves the units with coordinate < split to the front; returns where the rest begin.
    static int Partition(QuadTree tree, int start, int end, float split, bool vertical)
    {
        var keys = vertical ? tree.Y : tree.X;
        int i = start, j = end - 1;
        while (true)
        {
            while (i <= j && keys[i] < split) i++;
            while (i <= j && keys[j] >= split) j--;
            if (i >= j) return i;
            (tree.X[i], tree.X[j]) = (tree.X[j], tree.X[i]);
            (tree.Y[i], tree.Y[j]) = (tree.Y[j], tree.Y[i]);
            (tree.Id[i], tree.Id[j]) = (tree.Id[j], tree.Id[i]);
            i++; j--;
        }
    }

    // ---- Querying ----

    // The squared distance from (x, y) to the nearest point of the node's box: no unit inside the
    // node can be closer than this.
    static float BoxDistance2(in Node n, float x, float y)
    {
        float dx = x < n.MinX ? n.MinX - x : x > n.MaxX ? x - n.MaxX : 0;
        float dy = y < n.MinY ? n.MinY - y : y > n.MaxY ? y - n.MaxY : 0;
        return dx * dx + dy * dy;
    }

    // Reused by every query: the nodes still to look at, and how close each one's box comes.
    // Depth-first, so it never holds more than 3 siblings per level plus the 4 last pushed.
    static readonly int[] pendingNode = new int[3 * MaxDepth + 4];
    static readonly float[] pendingDistance = new float[3 * MaxDepth + 4];

    static void Nearest(QuadTree tree, float x, float y, ref int best, ref float bestDistance2)
    {
        var nodes = tree.Nodes;
        if (nodes[0].Start == nodes[0].End) return; // no enemies at all
        pendingNode[0] = 0;
        pendingDistance[0] = BoxDistance2(nodes[0], x, y);
        int top = 1;

        while (top > 0)
        {
            top--;
            // A closer enemy may have turned up since this node was pushed.
            if (pendingDistance[top] > bestDistance2) continue;
            ref var node = ref nodes[pendingNode[top]];

            if (node.FirstChild < 0)
            {
                for (int k = node.Start; k < node.End; k++)
                {
                    float dx = tree.X[k] - x, dy = tree.Y[k] - y;
                    float d2 = dx * dx + dy * dy;
                    if (d2 < bestDistance2 || (d2 == bestDistance2 && tree.Id[k] < best))
                    {
                        best = tree.Id[k];
                        bestDistance2 = d2;
                    }
                }
                continue;
            }

            // Push the children that could still hold something closer, farthest first, so the
            // nearest one is looked at next. Once a close enemy is found, the far ones are skipped.
            int first = node.FirstChild, bottom = top;
            for (int k = 0; k < 4; k++)
            {
                ref var child = ref nodes[first + k];
                if (child.Start == child.End) continue;
                float d = BoxDistance2(child, x, y);
                if (d > bestDistance2) continue;
                int m = top++;
                while (m > bottom && pendingDistance[m - 1] < d)
                {
                    pendingNode[m] = pendingNode[m - 1];
                    pendingDistance[m] = pendingDistance[m - 1];
                    m--;
                }
                pendingNode[m] = first + k;
                pendingDistance[m] = d;
            }
        }
    }
}
