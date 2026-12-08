public static class Solution
{
    static readonly (int Dx, int Dy)[] Directions = [(0, -1), (1, 0), (0, 1), (-1, 0)];

    public static UnitPath[] FindPaths(TileMap map, MoveOrder[] orders)
    {
        var paths = new UnitPath[orders.Length];
        for (int i = 0; i < orders.Length; i++)
            paths[i] = FindPath(map, orders[i]);
        return paths;
    }

    // Still Dijkstra, with data structures made for the two questions it keeps asking:
    // "which open tile is cheapest?" and "have I seen this tile?"
    static UnitPath FindPath(TileMap map, MoveOrder order)
    {
        var start = (order.From.X, order.From.Y);
        var goal = (order.To.X, order.To.Y);

        var open = new PriorityQueue<(int X, int Y), int>();          // cheapest first, O(log n)
        var bestCost = new Dictionary<(int X, int Y), int>();          // cheapest known cost per tile
        var cameFrom = new Dictionary<(int X, int Y), (int X, int Y)>();
        var closed = new HashSet<(int X, int Y)>();                    // finished tiles, O(1) lookups

        open.Enqueue(start, 0);
        bestCost[start] = 0;

        while (open.TryDequeue(out var current, out int cost))
        {
            // A tile can be in the queue more than once (we add it again when we find a cheaper
            // way, instead of updating it). Only the first, cheapest copy counts.
            if (!closed.Add(current)) continue;

            if (current == goal)
                return new UnitPath(order.UnitId, cost, BuildPath(cameFrom, start, goal));

            foreach (var (dx, dy) in Directions)
            {
                (int X, int Y) next = (current.X + dx, current.Y + dy);
                if (!map.InBounds(next.X, next.Y) || !map.IsWalkable(next.X, next.Y)) continue;
                if (closed.Contains(next)) continue;

                int nextCost = cost + map.StepCost(next.X, next.Y);
                if (bestCost.TryGetValue(next, out int known) && known <= nextCost) continue;

                bestCost[next] = nextCost;
                cameFrom[next] = current;
                open.Enqueue(next, nextCost);
            }
        }

        return new UnitPath(order.UnitId, -1, []); // the goal can't be reached
    }

    static Cell[] BuildPath(Dictionary<(int X, int Y), (int X, int Y)> cameFrom, (int X, int Y) start, (int X, int Y) goal)
    {
        var steps = new List<Cell>();
        for (var tile = goal; tile != start; tile = cameFrom[tile])
            steps.Add(new Cell(tile.X, tile.Y));
        steps.Add(new Cell(start.X, start.Y));
        steps.Reverse();
        return steps.ToArray();
    }
}
