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
            // Emit: a new particle object for every spark.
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

            // Move and age every particle.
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

            // Clean up the dead ones. You can't Remove() inside a foreach over the same list,
            // so loop over a copy.
            foreach (var p in particles.ToList())
            {
                if (p.Life <= 0)
                    particles.Remove(p);
            }

            stats.PeakAlive = Math.Max(stats.PeakAlive, particles.Count);
            if (frame % Harness.SampleEvery == Harness.SampleEvery - 1)
            {
                stats.AliveSamples.Add(particles.Count(p => p.Life > 0));
                stats.Checksum += particles.Sum(p =>
                    (long)MathF.Round(p.Position.X) + 7 * (long)MathF.Round(p.Position.Y));
            }
        }

        return stats;
    }
}
