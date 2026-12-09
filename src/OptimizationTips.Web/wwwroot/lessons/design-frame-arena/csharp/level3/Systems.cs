// The systems own no buffers any more: what they need for the frame comes from FrameData
// (built once, shared by all of them) or from the arena.
public static class Systems
{
    // AI: size up the agents in sight, then pick a state and a target.
    public static void Ai(World world, FrameData frame, FrameArena arena)
    {
        int n = world.Agents.Length;

        // Every agent's support (its health plus that of the allies it can see), worked out once
        // for the frame. Choosing a target reads the support of up to three enemies: a table
        // lookup each, not another query.
        var support = arena.Alloc<int>(n);
        for (int i = 0; i < n; i++)
        {
            int team = world.Team[i], sum = frame.Health[i];
            foreach (var seen in frame.SightingsOf(i))
                if (world.Team[seen.Agent] == team) sum += frame.Health[seen.Agent];
            support[i] = sum;
        }

        Span<int> nearest = stackalloc int[3];
        Span<float> nearestDistance2 = stackalloc float[3];

        for (int i = 0; i < n; i++)
        {
            var agent = world.Agents[i];
            var sightings = frame.SightingsOf(i);

            int enemies = 0, found = 0, threat = 0;
            for (int k = 0; k < sightings.Length; k++)
            {
                int other = sightings[k].Agent;
                if (world.Team[other] == agent.Team) continue;
                enemies++;
                threat += frame.Health[other];

                // Keep the 3 closest enemies, in order; ties keep the one seen first (like OrderBy).
                float d2 = sightings[k].Distance2;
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
            else if (threat > 2 * support[i])
            {
                agent.State = AgentState.Flee;
                agent.Target = world.Agents[nearest[0]];
            }
            else
            {
                // Go for whichever of the three closest has the least backup around it.
                int target = nearest[0];
                for (int k = 1; k < found; k++)
                    if (support[nearest[k]] < support[target]) target = nearest[k];
                agent.State = AgentState.Attack;
                agent.Target = world.Agents[target];
            }
        }
    }

    // Steering: add up the forces acting on each agent into a velocity. Besides its goal, an agent
    // keeps clear of everyone close by and flocks with nearby allies (cohesion and alignment).
    public static void Steering(World world, FrameData frame, FrameArena arena, int frameNumber)
    {
        const float separation2 = Harness.SeparationRadius * Harness.SeparationRadius;
        const float flock2 = Harness.FlockRadius * Harness.FlockRadius;
        for (int i = 0; i < world.Agents.Length; i++)
        {
            var agent = world.Agents[i];
            var sightings = frame.SightingsOf(i);

            // A temporary list of forces costs a pointer bump: no List, no garbage.
            var forces = arena.Alloc<Vec2>(sightings.Length + 3);
            int count = 0;
            forces[count++] = agent.State switch
            {
                AgentState.Attack => Seek(agent.Position, agent.Target.Position, agent.MaxSpeed),
                AgentState.Flee => Seek(agent.Target.Position, agent.Position, agent.MaxSpeed),
                _ => Wander(agent, frameNumber),
            };

            // The crowd and the flock are parts of the sight list: no second or third query.
            for (int k = 0; k < sightings.Length; k++)
                if (sightings[k].Distance2 < separation2)
                    forces[count++] = Separation(agent.Position, frame.Position[sightings[k].Agent]);

            int flock = 0;
            float centerX = 0, centerY = 0, headingX = 0, headingY = 0;
            for (int k = 0; k < sightings.Length; k++)
            {
                int other = sightings[k].Agent;
                if (sightings[k].Distance2 >= flock2 || world.Team[other] != agent.Team) continue;
                centerX += frame.Position[other].X; centerY += frame.Position[other].Y;
                var velocity = world.Agents[other].Velocity; // may already be this frame's: same as before
                headingX += velocity.X; headingY += velocity.Y;
                flock++;
            }
            if (flock > 0)
            {
                forces[count++] = Seek(agent.Position, new Vec2(centerX, centerY) / flock, agent.MaxSpeed * Harness.FlockWeight);
                forces[count++] = new Vec2(headingX, headingY) / flock * Harness.FlockWeight;
            }

            var total = Vec2.Zero;
            foreach (var force in forces[..count]) total += force;
            agent.Velocity = Limit(total, agent.MaxSpeed);
        }
    }

    // Physics: move, then take damage from every enemy touching you. The fallen respawn at the end.
    public static int Physics(World world, FrameData frame, int frameNumber)
    {
        const float contact2 = Harness.ContactRadius * Harness.ContactRadius;
        var max = new Vec2(world.Size - 1);
        for (int i = 0; i < world.Agents.Length; i++)
        {
            var agent = world.Agents[i];
            agent.Position = Vec2.Clamp(agent.Position + agent.Velocity, Vec2.Zero, max);
            frame.Position[i] = agent.Position;

            // Nobody moves more than MaxSpeedLimit a frame, so anyone touching us now was within
            // sight at the start of the frame: the sight list is still a complete candidate list.
            float x = agent.Position.X, y = agent.Position.Y;
            int damage = 0;
            foreach (var seen in frame.SightingsOf(i))
            {
                int other = seen.Agent;
                if (world.Team[other] == agent.Team) continue;
                float dx = frame.Position[other].X - x, dy = frame.Position[other].Y - y;
                if (dx * dx + dy * dy < contact2 && world.Agents[other].Health > 0)
                    damage++;
            }
            agent.Health -= damage;
        }

        int kills = 0;
        foreach (var fallen in world.Agents)
        {
            if (fallen.Health > 0) continue;
            kills++;
            fallen.Position = Harness.RespawnPoint(fallen.Team, frameNumber, fallen.Id, world.Size);
            fallen.Velocity = Vec2.Zero;
            fallen.Health = Harness.MaxHealth;
            fallen.State = AgentState.Wander;
            fallen.Target = null;
        }
        return kills;
    }

    // Render prep: the sprites for every agent, batched by layer. Each layer gets a block of the
    // arena big enough for one command per agent; the blocks are then closed up into one list.
    public static Span<DrawCommand> BuildDrawList(World world, FrameArena arena)
    {
        int n = world.Agents.Length;
        var commands = arena.Alloc<DrawCommand>(4 * n);
        Span<int> count = stackalloc int[4];
        count.Clear();
        foreach (var agent in world.Agents)
        {
            commands[count[0]++] = new(0, 0, agent.Position + new Vec2(0, 4), 0);
            commands[n + count[1]++] = new(1, 1 + agent.Team * 3 + (int)agent.State, agent.Position, agent.Team);
            if (agent.Health < Harness.MaxHealth)
                commands[2 * n + count[2]++] = new(2, 7, agent.Position - new Vec2(0, 12), agent.Health * 10 / Harness.MaxHealth);
            if (agent.State == AgentState.Attack)
                commands[3 * n + count[3]++] = new(3, 8, (agent.Position + agent.Target.Position) * 0.5f, agent.Team);
        }

        int total = count[0];
        for (int layer = 1; layer < 4; layer++)
        {
            commands.Slice(layer * n, count[layer]).CopyTo(commands[total..]);
            total += count[layer];
        }
        return commands[..total];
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
