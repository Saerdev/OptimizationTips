using System.Runtime.CompilerServices;

public enum AgentState { Wander, Attack, Flee }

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

// Frame-lifetime memory: one big buffer and a pointer. Alloc hands out the next slice and moves
// the pointer; Reset, at the start of every frame, takes it back to zero. Nothing is ever freed
// one at a time, and nothing allocated from it may be kept past the end of the frame.
public sealed class FrameArena
{
    readonly byte[] memory;
    int used, lastStart, highWater;

    public FrameArena(int capacityBytes) =>
        memory = GC.AllocateUninitializedArray<byte>(capacityBytes); // the arena never needs zeroing as a whole

    public int Capacity => memory.Length;
    public int HighWater => Math.Max(highWater, used); // the most any frame has used

    public void Reset()
    {
        highWater = Math.Max(highWater, used);
        used = 0;
    }

    // Like any bump allocator, this doesn't clear the memory: the caller writes before reading.
    public Span<T> Alloc<T>(int count) where T : unmanaged
    {
        int start = (used + 7) & ~7; // 8-byte alignment
        int bytes = count * Unsafe.SizeOf<T>();
        if (start + bytes > memory.Length)
            throw new InvalidOperationException("The frame arena is full: raise its budget.");
        lastStart = start;
        used = start + bytes;
        return MemoryMarshal.Cast<byte, T>(memory.AsSpan(start, bytes));
    }

    public Span<T> AllocZeroed<T>(int count) where T : unmanaged
    {
        var span = Alloc<T>(count);
        span.Clear();
        return span;
    }

    // Everything that is left, for a list whose final size isn't known yet. Follow it with TrimLast.
    public Span<T> AllocRemaining<T>() where T : unmanaged =>
        Alloc<T>((memory.Length - ((used + 7) & ~7)) / Unsafe.SizeOf<T>());

    // Gives back the unused end of the most recent allocation.
    public void TrimLast<T>(int keep) where T : unmanaged => used = lastStart + keep * Unsafe.SizeOf<T>();
}

// One agent seen by another, and the squared distance between them: plain data, so it can live
// in the arena.
public readonly record struct Sighting(int Agent, float Distance2);

// Everything the systems share during one frame. A ref struct: it can only live on the stack,
// so the compiler makes sure no one keeps it (and the arena memory behind it) past the frame.
public ref struct FrameData
{
    public Span<Vec2> Position;    // by agent id; physics keeps it current as agents move
    public Span<int> Health;          // by agent id, as the frame started (what the AI sees)
    public Span<int> SightingStart, SightingCount;
    public Span<Sighting> Sightings;  // everyone within sight of each agent, found once per frame

    public readonly ReadOnlySpan<Sighting> SightingsOf(int agent) => Sightings.Slice(SightingStart[agent], SightingCount[agent]);
}

public sealed class World
{
    public readonly Agent[] Agents;
    public readonly int[] Team;
    public readonly float Size;
    readonly int columns;

    public World(float size, Agent[] agents)
    {
        Size = size;
        Agents = agents;
        Team = agents.Select(a => a.Team).ToArray(); // at load time, not per frame
        columns = (int)(size / Harness.SightRadius) + 1;
    }

    int Cell(float v) => Math.Clamp((int)(v / Harness.SightRadius), 0, columns - 1);

    // Builds the grid and every agent's sightings, all in the arena. The one query per agent uses
    // the largest radius any system needs; each system filters the sightings for its own radius.
    public FrameData Perceive(FrameArena arena)
    {
        int n = Agents.Length, cells = columns * columns;
        var frame = new FrameData
        {
            Position = arena.Alloc<Vec2>(n),
            Health = arena.Alloc<int>(n),
            SightingStart = arena.Alloc<int>(n),
            SightingCount = arena.Alloc<int>(n),
        };
        for (int i = 0; i < n; i++)
        {
            frame.Position[i] = Agents[i].Position;
            frame.Health[i] = Agents[i].Health;
        }

        // The grid: a counting sort of agent ids by cell, with their positions copied alongside.
        var cellStart = arena.AllocZeroed<int>(cells + 1);
        var cellOf = arena.Alloc<int>(n);
        for (int i = 0; i < n; i++)
        {
            cellOf[i] = Cell(frame.Position[i].Y) * columns + Cell(frame.Position[i].X);
            cellStart[cellOf[i] + 1]++;
        }
        for (int c = 1; c <= cells; c++) cellStart[c] += cellStart[c - 1];
        var cursor = arena.Alloc<int>(cells);
        cellStart[..cells].CopyTo(cursor);
        var sortedId = arena.Alloc<int>(n);
        var sortedPosition = arena.Alloc<Vec2>(n);
        for (int i = 0; i < n; i++)
        {
            int k = cursor[cellOf[i]]++;
            sortedId[k] = i;
            sortedPosition[k] = frame.Position[i];
        }

        // We don't know yet how many sightings there will be, so take the rest of the arena and
        // give back what we didn't use. That only works for the most recent allocation.
        var sightings = arena.AllocRemaining<Sighting>();
        const float sight2 = Harness.SightRadius * Harness.SightRadius;
        int used = 0;
        for (int i = 0; i < n; i++)
        {
            float centerX = frame.Position[i].X, centerY = frame.Position[i].Y;
            frame.SightingStart[i] = used;
            int cx = cellOf[i] % columns, cy = cellOf[i] / columns;
            int x0 = cx > 0 ? cx - 1 : 0, x1 = cx < columns - 1 ? cx + 1 : cx;
            int y1 = cy < columns - 1 ? cy + 1 : cy;
            for (int y = cy > 0 ? cy - 1 : 0; y <= y1; y++)
            {
                int end = cellStart[y * columns + x1 + 1];
                for (int k = cellStart[y * columns + x0]; k < end; k++)
                {
                    // The hottest loop of the frame, so the distance is written out on the fields.
                    float dx = sortedPosition[k].X - centerX, dy = sortedPosition[k].Y - centerY;
                    float d2 = dx * dx + dy * dy;
                    if (d2 < sight2 && sortedId[k] != i)
                        sightings[used++] = new Sighting(sortedId[k], d2);
                }
            }
            frame.SightingCount[i] = used - frame.SightingStart[i];
        }
        arena.TrimLast<Sighting>(used);
        frame.Sightings = sightings[..used];
        return frame;
    }

}

// The frame loop. Everything temporary lives in the arena; Reset at the top of the frame
// frees all of last frame's temporaries at once.
public static class Game
{
    // Sized once for the biggest battle and reused: allocated at startup, like an engine would.
    static FrameArena arena;

    public static FrameReport Run(Scenario scenario)
    {
        var agents = new Agent[scenario.Agents.Length];
        for (int i = 0; i < agents.Length; i++)
        {
            var spawn = scenario.Agents[i];
            agents[i] = new Agent
            {
                Id = i, Team = spawn.Team, Position = spawn.Position,
                MaxSpeed = spawn.MaxSpeed, Health = Harness.MaxHealth,
            };
        }
        var world = new World(scenario.ArenaSize, agents);

        int budget = (1 << 18) + agents.Length * 2048;
        if (arena == null || arena.Capacity < budget) arena = new FrameArena(budget);

        uint drawChecksum = 2166136261;
        long drawCommands = 0;
        int kills = 0;
        for (int frame = 0; frame < Harness.Frames; frame++)
        {
            arena.Reset();
            var data = world.Perceive(arena);
            Systems.Ai(world, data, arena);
            Systems.Steering(world, data, arena, frame);
            kills += Systems.Physics(world, data, frame);

            foreach (ref readonly var command in Systems.BuildDrawList(world, arena))
            {
                drawChecksum = Harness.Hash(drawChecksum, command);
                drawCommands++;
            }
        }

        Console.WriteLine($"Frame arena: {arena.HighWater / 1024} KB used at the busiest frame, of {arena.Capacity / 1024} KB");

        long positions = 0;
        foreach (var agent in world.Agents)
            positions += (long)(agent.Position.X * 16) * 3 + (long)(agent.Position.Y * 16) * 7 + agent.Health;
        return new FrameReport(agents.Length, Harness.Frames, kills, drawCommands, drawChecksum, positions);
    }
}
