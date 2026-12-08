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

    // A*: like Dijkstra, but the queue is ordered by "cost so far + an estimate of the cost
    // still to go", so tiles in the direction of the goal come out first.
    static UnitPath FindPath(TileMap map, MoveOrder order)
    {
        var start = (order.From.X, order.From.Y);
        var goal = (order.To.X, order.To.Y);

        // The cheapest possible rest of the trip: every step costs at least 1 (grass), and we need
        // at least |dx| + |dy| steps. It never overestimates, so the first time the goal comes out
        // of the queue, its cost is the cheapest there is.
        int Estimate((int X, int Y) tile) => Math.Abs(goal.X - tile.X) + Math.Abs(goal.Y - tile.Y);

        var open = new PriorityQueue<(int X, int Y), int>();          // ordered by cost + estimate
        var bestCost = new Dictionary<(int X, int Y), int>();          // cheapest known cost per tile
        var cameFrom = new Dictionary<(int X, int Y), (int X, int Y)>();
        var closed = new HashSet<(int X, int Y)>();

        open.Enqueue(start, Estimate(start));
        bestCost[start] = 0;

        while (open.TryDequeue(out var current, out _))
        {
            if (!closed.Add(current)) continue; // an outdated, more expensive copy

            int cost = bestCost[current];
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
                open.Enqueue(next, nextCost + Estimate(next));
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
