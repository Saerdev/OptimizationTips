// AI: size up the agents in sight, then pick a state and a target.
public sealed class AiSystem
{
    public void Update(World world)
    {
        foreach (var agent in world.Agents)
        {
            // What this agent can see, and how far away each one is.
            var sightings = world.Nearby(agent.Position, Harness.SightRadius)
                .Where(o => o != agent)
                .Select(o => new Sighting(o, Vec2.DistanceSquared(o.Position, agent.Position)))
                .ToList();
            var enemies = sightings.Where(s => s.Agent.Team != agent.Team).ToList();
            var allies = sightings.Where(s => s.Agent.Team == agent.Team).ToList();

            if (enemies.Count == 0)
            {
                agent.State = AgentState.Wander;
                agent.Target = null;
                continue;
            }

            var nearest = enemies
                .OrderBy(s => s.Distance2)
                .Take(3)
                .Select(s => s.Agent)
                .ToList();

            int threat = enemies.Sum(s => s.Agent.Health);
            int support = agent.Health + allies.Sum(s => s.Agent.Health);
            if (threat > 2 * support)
            {
                // Badly outnumbered: run from the closest one.
                agent.State = AgentState.Flee;
                agent.Target = nearest[0];
            }
            else
            {
                // Go for whichever of the three closest has the least backup around it.
                agent.State = AgentState.Attack;
                agent.Target = nearest.OrderBy(e => Support(world, e)).First();
            }
        }
    }

    // How much fight an agent has on its side: its own health plus that of every ally it can see.
    static int Support(World world, Agent agent) =>
        agent.Health + world.Nearby(agent.Position, Harness.SightRadius)
            .Where(o => o != agent && o.Team == agent.Team)
            .Sum(o => o.Health);
}

// Steering: add up the forces acting on each agent into a velocity. Besides its goal, an agent
// keeps clear of everyone close by and flocks with nearby allies (cohesion and alignment).
public sealed class SteeringSystem
{
    public void Update(World world, int frame)
    {
        foreach (var agent in world.Agents)
        {
            var forces = new List<Vec2>();
            switch (agent.State)
            {
                case AgentState.Attack: forces.Add(Seek(agent.Position, agent.Target.Position, agent.MaxSpeed)); break;
                case AgentState.Flee: forces.Add(Seek(agent.Target.Position, agent.Position, agent.MaxSpeed)); break;
                default: forces.Add(Wander(agent, frame)); break;
            }

            var crowd = world.Nearby(agent.Position, Harness.SeparationRadius).Where(o => o != agent);
            forces.AddRange(crowd.Select(o => Separation(agent.Position, o.Position)));

            var flock = world.Nearby(agent.Position, Harness.FlockRadius)
                .Where(o => o != agent && o.Team == agent.Team)
                .ToList();
            if (flock.Count > 0)
            {
                var center = flock.Select(o => o.Position).Aggregate(Vec2.Zero, (sum, p) => sum + p) / flock.Count;
                var heading = flock.Select(o => o.Velocity).Aggregate(Vec2.Zero, (sum, v) => sum + v) / flock.Count;
                forces.Add(Seek(agent.Position, center, agent.MaxSpeed * Harness.FlockWeight));
                forces.Add(heading * Harness.FlockWeight);
            }

            var total = forces.Aggregate(Vec2.Zero, (sum, force) => sum + force);
            agent.Velocity = Limit(total, agent.MaxSpeed);
        }
    }

    // The steering helpers run for every agent every frame, so they work on the fields directly.
    public static Vec2 Seek(Vec2 from, Vec2 to, float speed)
    {
        float dx = to.X - from.X, dy = to.Y - from.Y;
        float length = MathF.Sqrt(dx * dx + dy * dy);
        if (length <= 0) return Vec2.Zero;
        float scale = speed / length;
        return new Vec2(dx * scale, dy * scale);
    }

    public static Vec2 Separation(Vec2 me, Vec2 other)
    {
        float dx = me.X - other.X, dy = me.Y - other.Y;
        float d2 = dx * dx + dy * dy;
        if (d2 <= 0) return Vec2.Zero;
        float scale = Harness.SeparationStrength / d2;
        return new Vec2(dx * scale, dy * scale);
    }

    // No enemy in sight: drift towards the other side, with a bit of jitter.
    public static Vec2 Wander(Agent agent, int frame)
    {
        var heading = new Vec2((agent.Team == 0 ? 1 : -1) + 0.5f * Harness.Noise(frame, agent.Id, 0), Harness.Noise(frame, agent.Id, 1));
        return Seek(Vec2.Zero, heading, agent.MaxSpeed * 0.5f);
    }

    public static Vec2 Limit(Vec2 v, float max)
    {
        float length = MathF.Sqrt(v.X * v.X + v.Y * v.Y);
        if (length <= max) return v;
        float scale = max / length;
        return new Vec2(v.X * scale, v.Y * scale);
    }
}

// Physics: move, then take damage from every enemy touching you. The fallen respawn at the end.
public sealed class PhysicsSystem
{
    public int Kills;

    public void Update(World world, int frame)
    {
        var max = new Vec2(world.Size - 1);
        foreach (var agent in world.Agents)
        {
            agent.Position = Vec2.Clamp(agent.Position + agent.Velocity, Vec2.Zero, max);

            var touching = world.Nearby(agent.Position, Harness.ContactRadius)
                .Where(o => o.Team != agent.Team && o.Health > 0)
                .ToArray();
            agent.Health -= touching.Length;
        }

        foreach (var fallen in world.Agents.Where(a => a.Health <= 0).ToList())
        {
            Kills++;
            fallen.Position = Harness.RespawnPoint(fallen.Team, frame, fallen.Id, world.Size);
            fallen.Velocity = Vec2.Zero;
            fallen.Health = Harness.MaxHealth;
            fallen.State = AgentState.Wander;
            fallen.Target = null;
        }
    }
}

// Render prep: the sprites for every agent, batched by layer (one draw call per layer).
public sealed class RenderSystem
{
    public List<DrawCommand> BuildDrawList(World world)
    {
        var commands = new List<DrawCommand>();
        foreach (var agent in world.Agents)
            commands.AddRange(SpritesFor(agent));

        return commands
            .GroupBy(c => c.Layer)
            .OrderBy(g => g.Key)
            .SelectMany(g => g)
            .ToList();
    }

    static List<DrawCommand> SpritesFor(Agent agent)
    {
        var sprites = new List<DrawCommand>
        {
            new(0, 0, agent.Position + new Vec2(0, 4), 0),                                // shadow
            new(1, 1 + agent.Team * 3 + (int)agent.State, agent.Position, agent.Team),       // body
        };
        if (agent.Health < Harness.MaxHealth)
            sprites.Add(new(2, 7, agent.Position - new Vec2(0, 12), agent.Health * 10 / Harness.MaxHealth));
        if (agent.State == AgentState.Attack)
            sprites.Add(new(3, 8, (agent.Position + agent.Target.Position) * 0.5f, agent.Team));
        return sprites;
    }
}
