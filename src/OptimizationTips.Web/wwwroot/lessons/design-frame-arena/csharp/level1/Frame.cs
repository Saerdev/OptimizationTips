public enum AgentState { Wander, Attack, Flee }

// One agent seen by another, and the squared distance between them.
public sealed record Sighting(Agent Agent, float Distance2);

public sealed class Agent
{
    public int Id;
    public int Team;
    public Vec2 Position;
    public Vec2 Velocity;
    public float MaxSpeed;
    public int Health;
    public AgentState State;
    public Agent Target;
}

// The game world, with a uniform grid (cells as big as the sight radius) for neighbour queries.
public sealed class World
{
    public readonly List<Agent> Agents = new();
    public readonly float Size;

    readonly List<Agent>[] cells;
    readonly int columns;

    public World(float size)
    {
        Size = size;
        columns = (int)(size / Harness.SightRadius) + 1;
        cells = new List<Agent>[columns * columns];
        for (int i = 0; i < cells.Length; i++) cells[i] = new List<Agent>();
    }

    int Cell(float v) => Math.Clamp((int)(v / Harness.SightRadius), 0, columns - 1);

    public void RebuildGrid()
    {
        foreach (var cell in cells) cell.Clear();
        foreach (var agent in Agents)
            cells[Cell(agent.Position.Y) * columns + Cell(agent.Position.X)].Add(agent);
    }

    // Every agent within `radius` (up to the sight radius) of `center`, including one standing on it.
    public IEnumerable<Agent> Nearby(Vec2 center, float radius)
    {
        int cx = Cell(center.X), cy = Cell(center.Y);
        for (int y = Math.Max(cy - 1, 0); y <= Math.Min(cy + 1, columns - 1); y++)
            for (int x = Math.Max(cx - 1, 0); x <= Math.Min(cx + 1, columns - 1); x++)
                foreach (var agent in cells[y * columns + x])
                    if (Vec2.DistanceSquared(agent.Position, center) < radius * radius)
                        yield return agent;
    }
}

// The frame loop: each system runs over the whole world, in order.
public static class Game
{
    public static FrameReport Run(Scenario scenario)
    {
        var world = new World(scenario.ArenaSize);
        for (int i = 0; i < scenario.Agents.Length; i++)
        {
            var spawn = scenario.Agents[i];
            world.Agents.Add(new Agent
            {
                Id = i, Team = spawn.Team, Position = spawn.Position,
                MaxSpeed = spawn.MaxSpeed, Health = Harness.MaxHealth,
            });
        }

        var ai = new AiSystem();
        var steering = new SteeringSystem();
        var physics = new PhysicsSystem();
        var render = new RenderSystem();

        uint drawChecksum = 2166136261;
        long drawCommands = 0;
        for (int frame = 0; frame < Harness.Frames; frame++)
        {
            world.RebuildGrid();
            ai.Update(world);
            steering.Update(world, frame);
            physics.Update(world, frame);

            foreach (var command in render.BuildDrawList(world))
            {
                drawChecksum = Harness.Hash(drawChecksum, command);
                drawCommands++;
            }
        }

        long positions = 0;
        foreach (var agent in world.Agents)
            positions += (long)(agent.Position.X * 16) * 3 + (long)(agent.Position.Y * 16) * 7 + agent.Health;
        return new FrameReport(world.Agents.Count, Harness.Frames, physics.Kills, drawCommands, drawChecksum, positions);
    }
}
