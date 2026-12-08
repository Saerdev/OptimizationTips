public static class Solution
{
    public static SimulationStats Simulate(Scenario scenario)
    {
        var stats = new SimulationStats();

        // The pool: one array per field ("struct of arrays"), allocated once. Slots 0..count-1
        // hold the live particles, packed together with no gaps.
        int capacity = scenario.MaxParticles;
        var x = new float[capacity];
        var y = new float[capacity];
        var vx = new float[capacity];
        var vy = new float[capacity];
        var life = new int[capacity];
        int count = 0;

        for (int frame = 0; frame < Harness.Frames; frame++)
        {
            // Emit: fill the next free slots. No objects are created.
            var spawns = scenario.SpawnsByFrame[frame];
            if (count + spawns.Length > capacity)
                throw new InvalidOperationException("Particle pool is full.");
            for (int s = 0; s < spawns.Length; s++)
            {
                x[count] = spawns[s].X;
                y[count] = spawns[s].Y;
                vx[count] = spawns[s].VelocityX;
                vy[count] = spawns[s].VelocityY;
                life[count] = spawns[s].Life;
                count++;
            }
            stats.Spawned += spawns.Length;

            // Move, age and remove in a single pass. A dead particle's slot is filled with the
            // last live particle (swap-remove), so nothing shifts. Order changes, which is fine:
            // nothing here depends on it. Don't advance i: the moved particle needs its update.
            int i = 0;
            while (i < count)
            {
                float velocityX = vx[i];
                float velocityY = vy[i] + Harness.Gravity * Harness.Dt;
                velocityX *= Harness.Drag;
                velocityY *= Harness.Drag;
                float positionX = x[i] + velocityX * Harness.Dt;
                float positionY = y[i] + velocityY * Harness.Dt;
                if (positionY > Harness.Ground)
                {
                    positionY = Harness.Ground;
                    velocityY = -velocityY * Harness.Bounce;
                }

                int lifeLeft = life[i] - 1;
                if (lifeLeft > 0)
                {
                    x[i] = positionX;
                    y[i] = positionY;
                    vx[i] = velocityX;
                    vy[i] = velocityY;
                    life[i] = lifeLeft;
                    i++;
                }
                else
                {
                    count--;
                    x[i] = x[count];
                    y[i] = y[count];
                    vx[i] = vx[count];
                    vy[i] = vy[count];
                    life[i] = life[count];
                }
            }

            stats.PeakAlive = Math.Max(stats.PeakAlive, count);
            if (frame % Harness.SampleEvery == Harness.SampleEvery - 1)
            {
                stats.AliveSamples.Add(count);
                long checksum = 0; // a plain sum, so the changed order doesn't matter
                for (int j = 0; j < count; j++)
                    checksum += (long)MathF.Round(x[j]) + 7 * (long)MathF.Round(y[j]);
                stats.Checksum += checksum;
            }
        }

        return stats;
    }
}
