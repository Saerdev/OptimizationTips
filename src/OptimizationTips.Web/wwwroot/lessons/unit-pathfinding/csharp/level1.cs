public static class Solution
{
    class Node
    {
        public int X;
        public int Y;
        public int Cost;    // cheapest known cost from the start to this tile
        public Node Parent; // the tile we came from, to rebuild the path at the end
    }

    static readonly (int Dx, int Dy)[] Directions = [(0, -1), (1, 0), (0, 1), (-1, 0)];

    public static UnitPath[] FindPaths(TileMap map, MoveOrder[] orders)
    {
        var paths = new UnitPath[orders.Length];
        for (int i = 0; i < orders.Length; i++)
            paths[i] = FindPath(map, orders[i]);
        return paths;
    }

    // Dijkstra's algorithm: always expand the cheapest tile we haven't finished yet.
    static UnitPath FindPath(TileMap map, MoveOrder order)
    {
        var open = new List<Node> { new Node { X = order.From.X, Y = order.From.Y, Cost = 0 } };
        var closed = new List<Node>();

        while (open.Count > 0)
        {
            // Take the cheapest tile out of the open list.
            var current = open.OrderBy(n => n.Cost).First();
            open.Remove(current);

            if (current.X == order.To.X && current.Y == order.To.Y)
                return new UnitPath(order.UnitId, current.Cost, BuildPath(current));

            closed.Add(current);

            foreach (var (dx, dy) in Directions)
            {
                int x = current.X + dx, y = current.Y + dy;
                if (!map.InBounds(x, y) || !map.IsWalkable(x, y)) continue;
                if (closed.Any(c => c.X == x && c.Y == y)) continue; // already finished

                int cost = current.Cost + map.StepCost(x, y);
                var existing = open.FirstOrDefault(n => n.X == x && n.Y == y);
                if (existing == null)
                {
                    open.Add(new Node { X = x, Y = y, Cost = cost, Parent = current });
                }
                else if (cost < existing.Cost)
                {
                    existing.Cost = cost; // found a cheaper way to a tile we'd already seen
                    existing.Parent = current;
                }
            }
        }

        return new UnitPath(order.UnitId, -1, []); // the goal can't be reached
    }

    static Cell[] BuildPath(Node goal)
    {
        var steps = new List<Cell>();
        for (var node = goal; node != null; node = node.Parent)
            steps.Add(new Cell(node.X, node.Y));
        steps.Reverse();
        return steps.ToArray();
    }
}
