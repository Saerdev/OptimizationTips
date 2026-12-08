using System.Numerics;

public static class Solution
{
    public class Particle
    {
        public Vector2 Position;
        public Vector2 Velocity;
        public int Life; // frames left
    }

    public static SimulationStats Simulate(Scenario scenario)
    {
        var stats = new SimulationStats();
        var particles = new List<Particle>();

        for (int frame = 0; frame < Harness.Frames; frame++)
        {
            foreach (var spawn in scenario.SpawnsByFrame[frame])
            {
                particles.Add(new Particle
                {
                    Position = new Vector2(spawn.X, spawn.Y),
                    Velocity = new Vector2(spawn.VelocityX, spawn.VelocityY),
                    Life = spawn.Life,
                });
                stats.Spawned++;
            }

            foreach (var p in particles)
            {
                p.Velocity.Y += Harness.Gravity * Harness.Dt;
                p.Velocity *= Harness.Drag;
                p.Position += p.Velocity * Harness.Dt;
                if (p.Position.Y > Harness.Ground)
                {
                    p.Position.Y = Harness.Ground;
                    p.Velocity.Y = -p.Velocity.Y * Harness.Bounce;
                }
                p.Life--;
            }

            // One pass: every survivor moves at most once, straight to its new slot.
            // No copy of the list, no search, no shifting the tail once per dead particle.
            particles.RemoveAll(p => p.Life <= 0);

            stats.PeakAlive = Math.Max(stats.PeakAlive, particles.Count);
            if (frame % Harness.SampleEvery == Harness.SampleEvery - 1)
            {
                stats.AliveSamples.Add(particles.Count);
                long checksum = 0;
                foreach (var p in particles)
                    checksum += (long)MathF.Round(p.Position.X) + 7 * (long)MathF.Round(p.Position.Y);
                stats.Checksum += checksum;
            }
        }

        return stats;
    }
}
