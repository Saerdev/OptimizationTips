// AI: size up the agents in sight, then pick a state and a target.
public sealed class AiSystem
{
    // This system's own scratch space, reused for every agent on every frame.
    readonly List<Agent> visible = new();
    readonly List<Agent> backup = new();
    readonly Agent[] nearest = new Agent[3];
    readonly float[] nearestDistance2 = new float[3];

    public void Update(World world)
    {
        foreach (var agent in world.Agents)
        {
            world.QueryInto(agent.Position, Harness.SightRadius, visible);

            int enemies = 0, found = 0, threat = 0, support = agent.Health;
            foreach (var other in visible)
            {
                if (other == agent) continue;
                if (other.Team == agent.Team) { support += other.Health; continue; }
                enemies++;
                threat += other.Health;

                // Keep the 3 closest enemies, in order; ties keep the one seen first (like OrderBy).
                float d2 = Vec2.DistanceSquared(other.Position, agent.Position);
                if (found == 3 && d2 >= nearestDistance2[2]) continue;
                int slot = Math.Min(found, 2);
                while (slot > 0 && nearestDistance2[slot - 1] > d2)
                {
                    nearest[slot] = nearest[slot - 1];
                    nearestDistance2[slot] = nearestDistance2[slot - 1];
                    slot--;
                }
                nearest[slot] = other;
                nearestDistance2[slot] = d2;
                if (found < 3) found++;
            }

            if (enemies == 0)
            {
                agent.State = AgentState.Wander;
                agent.Target = null;
            }
            else if (threat > 2 * support)
            {
                agent.State = AgentState.Flee;
                agent.Target = nearest[0];
            }
            else
            {
                // Go for whichever of the three closest has the least backup around it.
                var target = nearest[0];
                int targetSupport = Support(world, target);
                for (int k = 1; k < found; k++)
                {
                    int s = Support(world, nearest[k]);
                    if (s < targetSupport) { target = nearest[k]; targetSupport = s; }
                }
                agent.State = AgentState.Attack;
                agent.Target = target;
            }
        }
    }

    // How much fight an agent has on its side: its own health plus that of every ally it can see.
    // A query of its own, into a second buffer: `visible` still belongs to the agent being decided.
    int Support(World world, Agent agent)
    {
        world.QueryInto(agent.Position, Harness.SightRadius, backup);
        int support = agent.Health;
        foreach (var other in backup)
            if (other != agent && other.Team == agent.Team) support += other.Health;
        return support;
    }
}

// Steering: add up the forces acting on each agent into a velocity. Besides its goal, an agent
// keeps clear of everyone close by and flocks with nearby allies (cohesion and alignment).
public sealed class SteeringSystem
{
    readonly List<Agent> nearby = new();
    readonly List<Vec2> forces = new();

    public void Update(World world, int frame)
    {
        foreach (var agent in world.Agents)
        {
            forces.Clear();
            switch (agent.State)
            {
                case AgentState.Attack: forces.Add(Seek(agent.Position, agent.Target.Position, agent.MaxSpeed)); break;
                case AgentState.Flee: forces.Add(Seek(agent.Target.Position, agent.Position, agent.MaxSpeed)); break;
                default: forces.Add(Wander(agent, frame)); break;
            }

            world.QueryInto(agent.Position, Harness.SeparationRadius, nearby);
            foreach (var other in nearby)
                if (other != agent) forces.Add(Separation(agent.Position, other.Position));

            world.QueryInto(agent.Position, Harness.FlockRadius, nearby);
            int flock = 0;
            Vec2 center = Vec2.Zero, heading = Vec2.Zero;
            foreach (var other in nearby)
            {
                if (other == agent || other.Team != agent.Team) continue;
                center += other.Position;
                heading += other.Velocity;
                flock++;
            }
            if (flock > 0)
            {
                forces.Add(Seek(agent.Position, center / flock, agent.MaxSpeed * Harness.FlockWeight));
                forces.Add(heading / flock * Harness.FlockWeight);
            }

            var total = Vec2.Zero;
            foreach (var force in forces) total += force;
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
    readonly List<Agent> touching = new();

    public void Update(World world, int frame)
    {
        var max = new Vec2(world.Size - 1);
        foreach (var agent in world.Agents)
        {
            agent.Position = Vec2.Clamp(agent.Position + agent.Velocity, Vec2.Zero, max);

            world.QueryInto(agent.Position, Harness.ContactRadius, touching);
            int damage = 0;
            foreach (var other in touching)
                if (other.Team != agent.Team && other.Health > 0) damage++;
            agent.Health -= damage;
        }

        foreach (var fallen in world.Agents)
        {
            if (fallen.Health > 0) continue;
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
    // One list per layer and the final draw list: cleared every frame, never reallocated
    // once they've grown to the busiest frame.
    readonly List<DrawCommand>[] layers = [new(), new(), new(), new()];
    readonly List<DrawCommand> drawList = new();

    public List<DrawCommand> BuildDrawList(World world)
    {
        foreach (var layer in layers) layer.Clear();
        foreach (var agent in world.Agents)
        {
            layers[0].Add(new(0, 0, agent.Position + new Vec2(0, 4), 0));
            layers[1].Add(new(1, 1 + agent.Team * 3 + (int)agent.State, agent.Position, agent.Team));
            if (agent.Health < Harness.MaxHealth)
                layers[2].Add(new(2, 7, agent.Position - new Vec2(0, 12), agent.Health * 10 / Harness.MaxHealth));
            if (agent.State == AgentState.Attack)
                layers[3].Add(new(3, 8, (agent.Position + agent.Target.Position) * 0.5f, agent.Team));
        }

        drawList.Clear();
        foreach (var layer in layers) drawList.AddRange(layer);
        return drawList;
    }
}
