public static class Solution
{
    public static UnitPath[] FindPaths(TileMap map, MoveOrder[] orders)
    {
        // ---- Once per frame: the map as one flat array of step costs, with a wall border. ----
        int stride = map.Width + 2;
        int size = stride * (map.Height + 2);
        var stepCost = new int[size]; // 0 = wall
        for (int y = 0; y < map.Height; y++)
            for (int x = 0; x < map.Width; x++)
                if (map.IsWalkable(x, y))
                    stepCost[(y + 1) * stride + x + 1] = map.StepCost(x, y);

        int[] offsets = [-stride, 1, stride, -1]; // north, east, south, west

        // ---- The units that were sent to the same tile share one search. ----
        var unitsByGoal = new Dictionary<int, List<int>>();
        for (int i = 0; i < orders.Length; i++)
        {
            int goal = (orders[i].To.Y + 1) * stride + orders[i].To.X + 1;
            if (!unitsByGoal.TryGetValue(goal, out var units))
                unitsByGoal[goal] = units = [];
            units.Add(i);
        }

        // The flow field: for every tile, the cost to walk from there to the goal, and which
        // neighbour to step onto next. Reused for every goal, with the same numbering trick.
        var costToGoal = new int[size];
        var nextStep = new int[size];
        var seenIn = new int[size];
        var closedIn = new int[size];
        var waitingIn = new int[size]; // tiles where a unit of this group stands
        var open = new MinHeap(1024);

        var paths = new UnitPath[orders.Length];
        int search = 0;
        foreach (var (goal, units) in unitsByGoal)
        {
            search++;

            // Which tiles do we need answers for? Once all of them are finished, we can stop.
            int waiting = 0;
            foreach (int i in units)
            {
                int start = (orders[i].From.Y + 1) * stride + orders[i].From.X + 1;
                if (waitingIn[start] != search)
                {
                    waitingIn[start] = search;
                    waiting++;
                }
            }

            // Dijkstra backwards, from the goal outwards. Walking from a neighbour onto `current`
            // costs stepCost[current], so that's what we add when we spread to the neighbour.
            open.Clear();
            costToGoal[goal] = 0;
            seenIn[goal] = search;
            open.Push(0, goal);

            while (open.Count > 0 && waiting > 0)
            {
                int current = open.Pop();
                if (closedIn[current] == search) continue;
                closedIn[current] = search;
                if (waitingIn[current] == search) waiting--;

                int nextCost = costToGoal[current] + stepCost[current];
                for (int d = 0; d < 4; d++)
                {
                    int neighbour = current + offsets[d];
                    if (stepCost[neighbour] == 0 || closedIn[neighbour] == search) continue;
                    if (seenIn[neighbour] == search && costToGoal[neighbour] <= nextCost) continue;

                    seenIn[neighbour] = search;
                    costToGoal[neighbour] = nextCost;
                    nextStep[neighbour] = current; // from there, step here
                    open.Push(nextCost, neighbour);
                }
            }

            // Every unit just follows the arrows downhill to the goal.
            foreach (int i in units)
            {
                int start = (orders[i].From.Y + 1) * stride + orders[i].From.X + 1;
                if (closedIn[start] != search)
                {
                    paths[i] = new UnitPath(orders[i].UnitId, -1, []); // the goal can't be reached
                    continue;
                }

                int length = 1;
                for (int tile = start; tile != goal; tile = nextStep[tile]) length++;
                var steps = new Cell[length];
                for (int tile = start, k = 0; k < length; tile = nextStep[tile], k++)
                    steps[k] = new Cell(tile % stride - 1, tile / stride - 1);

                paths[i] = new UnitPath(orders[i].UnitId, costToGoal[start], steps);
            }
        }
        return paths;
    }

    // A binary min-heap of tile indexes, ordered by priority (see level 4).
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
