public static class Solution
{
    public static UnitPath[] FindPaths(TileMap map, MoveOrder[] orders)
    {
        // ---- Once per frame: the map as one flat array of step costs. ----
        // Row by row, with a border of wall all around it: tile (x, y) lives at index
        // (y + 1) * stride + (x + 1), its neighbours are at index ± 1 and index ± stride,
        // and the border means we never have to check whether a neighbour is off the map.
        int stride = map.Width + 2;
        int size = stride * (map.Height + 2);
        var stepCost = new int[size]; // 0 = wall
        for (int y = 0; y < map.Height; y++)
            for (int x = 0; x < map.Width; x++)
                if (map.IsWalkable(x, y))
                    stepCost[(y + 1) * stride + x + 1] = map.StepCost(x, y);

        int[] offsets = [-stride, 1, stride, -1]; // north, east, south, west

        // ---- Search state, allocated once and reused by every unit. ----
        // Instead of clearing these arrays before each search, every search gets its own number.
        // A tile whose seenIn[] isn't the current search's number hasn't been reached yet.
        var bestCost = new int[size];
        var cameFrom = new int[size];
        var seenIn = new int[size];
        var closedIn = new int[size];
        var open = new MinHeap(1024);

        var paths = new UnitPath[orders.Length];
        for (int i = 0; i < orders.Length; i++)
        {
            var order = orders[i];
            int search = i + 1;
            int goalX = order.To.X + 1, goalY = order.To.Y + 1;
            int start = (order.From.Y + 1) * stride + order.From.X + 1;
            int goal = goalY * stride + goalX;

            open.Clear();
            bestCost[start] = 0;
            seenIn[start] = search;
            open.Push(Math.Abs(goalX - order.From.X - 1) + Math.Abs(goalY - order.From.Y - 1), start);

            int found = -1;
            while (open.Count > 0)
            {
                int current = open.Pop();
                if (closedIn[current] == search) continue; // an outdated, more expensive copy
                closedIn[current] = search;

                int cost = bestCost[current];
                if (current == goal)
                {
                    found = cost;
                    break;
                }

                for (int d = 0; d < 4; d++)
                {
                    int next = current + offsets[d];
                    int step = stepCost[next];
                    if (step == 0 || closedIn[next] == search) continue; // wall, or finished

                    int nextCost = cost + step;
                    if (seenIn[next] == search && bestCost[next] <= nextCost) continue;

                    seenIn[next] = search;
                    bestCost[next] = nextCost;
                    cameFrom[next] = current;
                    int x = next % stride, y = next / stride;
                    open.Push(nextCost + Math.Abs(goalX - x) + Math.Abs(goalY - y), next);
                }
            }

            paths[i] = found < 0
                ? new UnitPath(order.UnitId, -1, [])
                : new UnitPath(order.UnitId, found, BuildPath(cameFrom, start, goal, stride));
        }
        return paths;
    }

    static Cell[] BuildPath(int[] cameFrom, int start, int goal, int stride)
    {
        int length = 1;
        for (int tile = goal; tile != start; tile = cameFrom[tile]) length++;

        var steps = new Cell[length];
        for (int tile = goal, k = length - 1; k >= 0; tile = cameFrom[tile], k--)
            steps[k] = new Cell(tile % stride - 1, tile / stride - 1);
        return steps;
    }

    // A binary min-heap of tile indexes, ordered by priority. Each entry is one long:
    // the priority in the high 32 bits and the tile index in the low 32, so comparing
    // two entries is a single integer comparison.
    sealed class MinHeap(int capacity)
    {
        long[] items = new long[capacity];

        public int Count { get; private set; }

        public void Clear() => Count = 0;

        public void Push(int priority, int tile)
        {
            if (Count == items.Length) Array.Resize(ref items, items.Length * 2);
            long item = ((long)priority << 32) | (uint)tile;
            int i = Count++;
            while (i > 0)
            {
                int parent = (i - 1) >> 1;
                if (items[parent] <= item) break;
                items[i] = items[parent];
                i = parent;
            }
            items[i] = item;
        }

        public int Pop()
        {
            long top = items[0];
            long last = items[--Count];
            int i = 0;
            while (true)
            {
                int child = 2 * i + 1;
                if (child >= Count) break;
                if (child + 1 < Count && items[child + 1] < items[child]) child++;
                if (items[child] >= last) break;
                items[i] = items[child];
                i = child;
            }
            items[i] = last;
            return (int)top;
        }
    }
}
