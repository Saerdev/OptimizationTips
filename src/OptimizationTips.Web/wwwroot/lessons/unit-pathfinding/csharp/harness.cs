// The harness builds the test data and calls your Solution. It's identical for every level,
// so the timings compare like with like. Setup is not timed; Execute is.

// What a tile is made of. Units cross grass quickly, forest and swamp slowly, and walls not at all.
public enum Terrain : byte { Grass, Forest, Swamp, Wall }

// A tile position on the map: X goes east, Y goes south.
public readonly record struct Cell(int X, int Y);

public sealed class TileMap
{
    public TileMap(Terrain[,] tiles)
    {
        Tiles = tiles;
        Width = tiles.GetLength(0);
        Height = tiles.GetLength(1);
    }

    public int Width { get; }
    public int Height { get; }
    public Terrain[,] Tiles { get; } // Tiles[x, y]

    public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;

    public bool IsWalkable(int x, int y) => Tiles[x, y] != Terrain.Wall;

    // What it costs to step ONTO the tile at (x, y). Units move one tile at a time,
    // north, east, south or west. Walls can't be entered at all.
    public int StepCost(int x, int y) => Tiles[x, y] switch
    {
        Terrain.Grass => 1,
        Terrain.Forest => 3,
        Terrain.Swamp => 5,
        _ => throw new InvalidOperationException($"({x}, {y}) is a wall"),
    };
}

// One unit in the selection, and the tile the player clicked.
public readonly record struct MoveOrder(int UnitId, Cell From, Cell To);

// The cheapest route for one unit: every tile from From to To (both included), and its cost
// (the sum of StepCost over every tile after From). Cost is -1 and Steps is empty when the
// goal can't be reached. Several routes can share the cheapest cost; any of them is fine.
public sealed record UnitPath(int UnitId, int Cost, Cell[] Steps);

// Everything the pathfinder gets in one frame: the map, and every unit that was just told to move.
public sealed record MoveCommands(TileMap Map, MoveOrder[] Orders);

public static class Harness
{
    public const int MapWidth = 160;
    public const int MapHeight = 120;

    // The player drags a box around up to 40 units at a time and right-clicks a destination.
    public const int UnitsPerGroup = 40;

    // size = number of units ordered to move, in groups of 40. The map is the same at every size:
    // 160 × 120 tiles of grass with forests, swamps and stretches of wall (cliffs, ruins).
    // Players click somewhere on the screen they're looking at, so goals are 20 to 45 tiles away.
    public static MoveCommands Setup(int size)
    {
        var random = new Random(42);
        var map = BuildMap(random);

        Cell RandomWalkable(int minX, int minY, int maxX, int maxY)
        {
            minX = Math.Max(minX, 0); minY = Math.Max(minY, 0);
            maxX = Math.Min(maxX, map.Width - 1); maxY = Math.Min(maxY, map.Height - 1);
            while (true)
            {
                int x = random.Next(minX, maxX + 1), y = random.Next(minY, maxY + 1);
                if (map.IsWalkable(x, y)) return new Cell(x, y);
            }
        }

        var orders = new MoveOrder[size];
        int count = 0;
        while (count < size)
        {
            // Where the group stands, and where the player clicked.
            var center = RandomWalkable(4, 4, map.Width - 5, map.Height - 5);
            Cell goal;
            do goal = RandomWalkable(center.X - 45, center.Y - 45, center.X + 45, center.Y + 45);
            while (Math.Abs(goal.X - center.X) + Math.Abs(goal.Y - center.Y) is < 20 or > 45);

            // The units in the box, each on its own tile near the center.
            var taken = new HashSet<Cell>();
            for (int i = 0; i < UnitsPerGroup && count < size; i++)
            {
                Cell start;
                do start = RandomWalkable(center.X - 4, center.Y - 4, center.X + 4, center.Y + 4);
                while (!taken.Add(start));
                orders[count] = new MoveOrder(1001 + count, start, goal);
                count++;
            }
        }

        return new MoveCommands(map, orders);
    }

    static TileMap BuildMap(Random random)
    {
        var tiles = new Terrain[MapWidth, MapHeight];

        void Blob(Terrain terrain, int radius)
        {
            int cx = random.Next(MapWidth), cy = random.Next(MapHeight);
            for (int x = cx - radius; x <= cx + radius; x++)
                for (int y = cy - radius; y <= cy + radius; y++)
                {
                    int dx = x - cx, dy = y - cy;
                    if (x >= 0 && y >= 0 && x < MapWidth && y < MapHeight &&
                        dx * dx + dy * dy <= radius * radius && random.Next(100) < 85)
                        tiles[x, y] = terrain;
                }
        }

        for (int i = 0; i < 60; i++) Blob(Terrain.Forest, random.Next(2, 7));
        for (int i = 0; i < 20; i++) Blob(Terrain.Swamp, random.Next(2, 5));

        // Cliffs and ruined walls: straight runs, some of them with a gap to walk through.
        for (int i = 0; i < 90; i++)
        {
            bool horizontal = random.Next(2) == 0;
            int length = random.Next(5, 21);
            int x = random.Next(MapWidth), y = random.Next(MapHeight);
            int gap = random.Next(3) == 0 ? random.Next(1, length - 2) : -1;
            for (int k = 0; k < length; k++)
            {
                if (k == gap || k == gap + 1) continue;
                int wx = horizontal ? x + k : x, wy = horizontal ? y : y + k;
                if (wx < MapWidth && wy < MapHeight) tiles[wx, wy] = Terrain.Wall;
            }
        }

        return new TileMap(tiles);
    }

    public static UnitPath[] Execute(MoveCommands commands) =>
        Solution.FindPaths(commands.Map, commands.Orders);

    public static string Describe(UnitPath[] paths)
    {
        int reachable = 0, longest = 0, broken = 0;
        long totalCost = 0, checksum = 0;
        for (int i = 0; i < paths.Length; i++)
        {
            var p = paths[i];
            checksum += (long)(p.Cost + 1) * (i % 7 + 1) + p.UnitId;
            if (p.Cost < 0) continue;
            reachable++;
            totalCost += p.Cost;
            if (p.Cost > paths[longest].Cost) longest = i;
            // Every step must go to a neighbouring tile.
            for (int s = 1; s < p.Steps.Length; s++)
                if (Math.Abs(p.Steps[s].X - p.Steps[s - 1].X) + Math.Abs(p.Steps[s].Y - p.Steps[s - 1].Y) != 1)
                {
                    broken++;
                    break;
                }
        }
        var far = paths[longest];
        return $"{paths.Length} units, {reachable} can reach their goal, total path cost {totalCost}, " +
               $"longest: unit #{far.UnitId} at cost {far.Cost}, checksum {checksum}" +
               (broken > 0 ? $", {broken} BROKEN PATHS" : "");
    }
}
