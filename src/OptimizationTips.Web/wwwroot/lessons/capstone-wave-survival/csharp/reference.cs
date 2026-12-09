using System.Runtime.CompilerServices;

// The reference solution. Same game, same results, different shape:
//   - enemies, bullets and particles live in flat arrays (struct of arrays: one float array for x,
//     one for y, ...), one loop per system
//   - a uniform grid, built once a frame with a counting sort, for separation and bullet hits;
//     separation visits each overlapping pair once and pushes both enemies
//   - hits go into an event queue that is processed in one batch after the collision pass
//   - the combat log stores plain records and only formats the lines that are kept
//   - the HUD keeps running totals and only rebuilds its text when a value changed
//   - the renderer culls first and only sorts the units that are on screen
// Nothing is allocated per frame once the arrays have grown to the biggest wave.
public static class Solution
{
    // ---- Per-kind tables (index = (int)EnemyKind) ----
    static readonly float[] KindRadius = [9f, 7f, 16f];
    const float MaxRadius = 16;
    static readonly float[] KindSpeed = [2.2f, 3.4f, 1.3f];
    static readonly int[] KindHealth = [30, 15, 120];
    static readonly string[] KindName = ["Grunt", "Runner", "Brute"];

    const float CellSize = 32; // ≥ the biggest overlap distance (two brutes: 16 + 16)
    const float TurretRange = 450;
    static readonly int Columns = (int)(Harness.ArenaSize / CellSize) + 1;

    // ---- Enemies, in id order (removal keeps the order: bullets hit the lowest id first) ----
    static int enemyCount;
    static int[] enemyId = new int[256], enemyHealth = new int[256], enemyCooldown = new int[256];
    static byte[] enemyKind = new byte[256];
    static float[] enemyX = new float[256], enemyY = new float[256];
    static float[] enemyRadius = new float[256];

    // ---- Bullets, in id order (they're processed in the order they were fired) ----
    static int bulletCount;
    static int[] bulletId = new int[256], bulletDamage = new int[256], bulletLife = new int[256];
    static sbyte[] bulletSource = new sbyte[256]; // -1 = the player, 0..3 = a turret
    static float[] bulletX = new float[256], bulletY = new float[256];
    static float[] bulletVelocityX = new float[256], bulletVelocityY = new float[256];

    // ---- Particles: a pool with swap-remove (they're independent and drawn additively) ----
    static int particleCount;
    static int[] particleId = new int[1024], particleLife = new int[1024];
    static float[] particleX = new float[1024], particleY = new float[1024];
    static float[] particleVelocityX = new float[1024], particleVelocityY = new float[1024];

    // ---- The grid: enemy slots sorted by cell ----
    // It only covers the box around the enemies (gridLeft, gridTop, gridColumns × gridRows cells),
    // so clearing and summing the cell counts costs less than the whole 3,000 px arena would.
    static int[] cellStart = new int[Columns * Columns + 1];
    static int gridLeft, gridTop, gridColumns, gridRows;
    static int[] cellOfEnemy = new int[256], sortedSlot = new int[256], sortedIndex = new int[256];
    static short[] cellXOf = new short[256], cellYOf = new short[256];

    // What separation reads and writes, copied in cell order so each scan walks contiguous memory.
    struct Body
    {
        public float X, Y, Radius;
        public short CellX, CellY; // the cell's column and row in the grid's box
        public int PushX, PushY;
    }
    static Body[] bodies = new Body[256];

    // ---- The hit queue, filled by the collision pass and processed right after it ----
    struct Hit
    {
        public int EnemyId, Damage, HealthAfter, MaxHealth;
        public byte Kind;
        public sbyte Source;
        public float X, Y;
    }
    static Hit[] hits = new Hit[64];
    static int hitCount;

    // ---- The combat log: the last LogLines entries as plain data, formatted at the very end ----
    struct LogEntry
    {
        public int Frame, EnemyId, Damage, HealthLeft;
        public byte Kind;
        public sbyte Source;
        public bool Killed;
    }
    static readonly LogEntry[] log = new LogEntry[Harness.LogLines];
    static int logWritten;

    // ---- Units on screen, packed as (y, id) for one integer sort ----
    static long[] unitKeys = new long[256], sortedUnitKeys = new long[256];
    static readonly int[] rowStart = new int[(int)(2 * Renderer.ViewHalfHeight) + 2];

    public static MatchReport Run(Scenario scenario, Renderer renderer)
    {
        enemyCount = bulletCount = particleCount = hitCount = logWritten = 0;
        int spawned = 0, nextBulletId = 0, nextParticleId = 0, sparkSequence = 0;
        int kills = 0, hitTotal = 0, playerDamage = 0;
        long score = 0;
        var damageByFrame = new int[Harness.Frames];
        int dps = 0;
        Span<int> alive = stackalloc int[3];
        alive.Clear();

        uint hudHash = 2166136261;
        string hudText = null;

        var turrets = scenario.Turrets;
        int turretCount = turrets.Length;
        var turretX = new float[turretCount];
        var turretY = new float[turretCount];
        for (int t = 0; t < turretCount; t++) { turretX[t] = turrets[t].X; turretY[t] = turrets[t].Y; }

        for (int frame = 0; frame < Harness.Frames; frame++)
        {
            float playerX = scenario.PlayerPath[frame].X, playerY = scenario.PlayerPath[frame].Y;

            // ---- Spawn ----
            foreach (var spawn in scenario.SpawnsByFrame[frame])
            {
                EnsureEnemyCapacity(enemyCount + 1);
                int s = enemyCount++;
                int k = (int)spawn.Kind;
                enemyId[s] = spawned++;
                enemyKind[s] = (byte)k;
                enemyX[s] = spawn.Position.X;
                enemyY[s] = spawn.Position.Y;
                enemyRadius[s] = KindRadius[k];
                enemyHealth[s] = KindHealth[k];
                enemyCooldown[s] = 0;
                alive[k]++;
            }

            // ---- Update and LateUpdate in one pass: steering, melee, regeneration, move ----
            // Separation is the only part that reads other enemies' positions, and Separate() has
            // already summed it from this frame's positions. Everything else an enemy does reads only
            // its own state, so it can move straight away: no velocity to store and read back.
            BuildGrid();
            Separate();
            bool regenerate = frame % 30 == 0;
            // The grid was built before the move. Rather than build it again for the bullets, remember
            // how far anyone moved and widen the bullet queries by that much.
            float moved = 0;
            for (int i = 0; i < enemyCount; i++)
            {
                float x = enemyX[i], y = enemyY[i];

                // The nearest of the five targets; ties go to the earlier one, like OrderBy.
                float dx = playerX - x, dy = playerY - y;
                float toPlayer = dx * dx + dy * dy, best = toPlayer;
                float targetX = playerX, targetY = playerY;
                for (int t = 0; t < turretCount; t++)
                {
                    dx = turretX[t] - x; dy = turretY[t] - y;
                    float d = dx * dx + dy * dy;
                    if (d < best) { best = d; targetX = turretX[t]; targetY = turretY[t]; }
                }
                float toX = targetX - x, toY = targetY - y;
                float length = MathF.Sqrt(toX * toX + toY * toY);
                float vx = 0, vy = 0;
                if (length > 0)
                {
                    float scale = KindSpeed[enemyKind[i]] / length;
                    vx = toX * scale; vy = toY * scale;
                }

                // Separation was summed by Separate(), each overlapping pair once.
                ref var body = ref bodies[sortedIndex[i]];
                vx += body.PushX / 256f;
                vy += body.PushY / 256f;

                if (enemyCooldown[i] > 0) enemyCooldown[i]--;
                else
                {
                    float reach = enemyRadius[i] + Harness.PlayerRadius;
                    if (toPlayer < reach * reach)
                    {
                        playerDamage += enemyKind[i] == (byte)EnemyKind.Brute ? 3 : 1;
                        enemyCooldown[i] = 30;
                    }
                }

                if (regenerate && enemyKind[i] == (byte)EnemyKind.Brute)
                    enemyHealth[i] = Math.Min(KindHealth[(int)EnemyKind.Brute], enemyHealth[i] + 2);

                float nextX = MathF.Min(MathF.Max(x + vx, 0), Harness.ArenaSize);
                float nextY = MathF.Min(MathF.Max(y + vy, 0), Harness.ArenaSize);
                moved = MathF.Max(moved, MathF.Max(MathF.Abs(nextX - x), MathF.Abs(nextY - y)));
                enemyX[i] = nextX;
                enemyY[i] = nextY;
            }

            // ---- Weapons ----
            if (frame % 3 == 0)
            {
                for (int k = 0; k < 8; k++)
                {
                    float angle = frame * 0.05f + k * (MathF.Tau / 8);
                    AddBullet(nextBulletId++, playerX, playerY, MathF.Cos(angle) * 9, MathF.Sin(angle) * 9, 6, 70, -1);
                }
            }
            if (frame % 6 == 0)
            {
                for (int t = 0; t < turretCount; t++)
                {
                    float tx = turretX[t], ty = turretY[t];
                    int target = -1;
                    float best = TurretRange * TurretRange;
                    for (int i = 0; i < enemyCount; i++)
                    {
                        float dx = enemyX[i] - tx, dy = enemyY[i] - ty;
                        float d = dx * dx + dy * dy;
                        if (d < best) { best = d; target = i; }
                    }
                    if (target < 0 || (enemyX[target] == tx && enemyY[target] == ty)) continue;
                    float aimX = enemyX[target] - tx, aimY = enemyY[target] - ty;
                    float length = MathF.Sqrt(aimX * aimX + aimY * aimY);
                    AddBullet(nextBulletId++, tx, ty, aimX / length * 11, aimY / length * 11, 10, 60, (sbyte)t);
                }
            }

            // ---- Bullets: move, then hit the lowest-id enemy they overlap (found through the grid) ----
            hitCount = 0;
            float search = 4 + MaxRadius + moved;
            for (int b = 0; b < bulletCount; b++)
            {
                float x = bulletX[b] += bulletVelocityX[b];
                float y = bulletY[b] += bulletVelocityY[b];
                if (--bulletLife[b] <= 0) continue;

                // Outside the arena still counts: an enemy at the edge can be hit by a bullet just past it.
                // Cells relative to the grid's box; a query that misses the box finds nobody.
                int x0 = Math.Max((int)MathF.Floor((x - search) / CellSize) - gridLeft, 0);
                int x1 = Math.Min((int)MathF.Floor((x + search) / CellSize) - gridLeft, gridColumns - 1);
                int y0 = Math.Max((int)MathF.Floor((y - search) / CellSize) - gridTop, 0);
                int y1 = Math.Min((int)MathF.Floor((y + search) / CellSize) - gridTop, gridRows - 1);
                int victim = -1;
                for (int row = y0; row <= y1 && x0 <= x1; row++)
                {
                    int end = cellStart[row * gridColumns + x1 + 1];
                    for (int n = cellStart[row * gridColumns + x0]; n < end; n++)
                    {
                        int j = sortedSlot[n];
                        if (enemyHealth[j] <= 0 || (victim >= 0 && j > victim)) continue;
                        float reach = 4 + enemyRadius[j];
                        float dx = x - enemyX[j], dy = y - enemyY[j];
                        if (dx * dx + dy * dy < reach * reach) victim = j;
                    }
                }
                if (victim < 0) continue;

                enemyHealth[victim] -= bulletDamage[b];
                bulletLife[b] = 0;
                if (hitCount == hits.Length) Array.Resize(ref hits, hits.Length * 2);
                hits[hitCount++] = new Hit
                {
                    EnemyId = enemyId[victim], Kind = enemyKind[victim], Damage = bulletDamage[b],
                    HealthAfter = enemyHealth[victim], MaxHealth = KindHealth[enemyKind[victim]],
                    Source = bulletSource[b], X = enemyX[victim], Y = enemyY[victim],
                };
            }

            // ---- Process the hit queue in one batch: score, log, particles ----
            for (int h = 0; h < hitCount; h++)
            {
                ref var hit = ref hits[h];
                bool killed = hit.HealthAfter <= 0;
                score += hit.Damage;
                hitTotal++;
                damageByFrame[frame] += hit.Damage;
                WriteLog(frame, hit, killed: false);
                Burst(ref nextParticleId, sparkSequence++, hit.X, hit.Y, 8);
                if (killed)
                {
                    kills++;
                    score += hit.MaxHealth;
                    alive[hit.Kind]--;
                    WriteLog(frame, hit, killed: true);
                    Burst(ref nextParticleId, sparkSequence++, hit.X, hit.Y, 24);
                }
            }

            // ---- Remove spent bullets and dead enemies, keeping the order ----
            int kept = 0;
            for (int b = 0; b < bulletCount; b++)
            {
                if (bulletLife[b] <= 0) continue;
                if (kept != b)
                {
                    bulletId[kept] = bulletId[b]; bulletDamage[kept] = bulletDamage[b]; bulletLife[kept] = bulletLife[b];
                    bulletSource[kept] = bulletSource[b]; bulletX[kept] = bulletX[b]; bulletY[kept] = bulletY[b];
                    bulletVelocityX[kept] = bulletVelocityX[b]; bulletVelocityY[kept] = bulletVelocityY[b];
                }
                kept++;
            }
            bulletCount = kept;

            kept = 0;
            int toughest = 0;
            for (int i = 0; i < enemyCount; i++)
            {
                if (enemyHealth[i] <= 0) continue;
                toughest = Math.Max(toughest, enemyHealth[i]);
                if (kept != i)
                {
                    enemyId[kept] = enemyId[i]; enemyKind[kept] = enemyKind[i]; enemyHealth[kept] = enemyHealth[i];
                    enemyCooldown[kept] = enemyCooldown[i]; enemyRadius[kept] = enemyRadius[i];
                    enemyX[kept] = enemyX[i]; enemyY[kept] = enemyY[i];
                }
                kept++;
            }
            enemyCount = kept;

            // ---- Particles: update, swap-remove the dead ----
            for (int p = 0; p < particleCount;)
            {
                particleX[p] += particleVelocityX[p];
                particleY[p] += particleVelocityY[p];
                particleVelocityX[p] *= 0.92f;
                particleVelocityY[p] *= 0.92f;
                if (--particleLife[p] > 0) { p++; continue; }
                int last = --particleCount;
                particleId[p] = particleId[last]; particleLife[p] = particleLife[last];
                particleX[p] = particleX[last]; particleY[p] = particleY[last];
                particleVelocityX[p] = particleVelocityX[last]; particleVelocityY[p] = particleVelocityY[last];
                // The particle moved into slot p (from the end) hasn't been updated yet: don't advance.
            }

            // ---- HUD: running totals, and new text only when something on it changed ----
            dps += damageByFrame[frame] - (frame >= 60 ? damageByFrame[frame - 60] : 0);
            int wave = frame / Harness.WaveInterval + 1, hp = Math.Max(0, 1000 - playerDamage);
            if (hudText == null || !SameHud(wave, hp, score, kills, alive, dps, toughest))
            {
                Remember(wave, hp, score, kills, alive, dps, toughest);
                hudText =
                    $"WAVE {wave}  HP {hp}/1000  SCORE {score:N0}  KILLS {kills}  " +
                    $"ENEMIES {enemyCount} (GRUNTS {alive[0]} RUNNERS {alive[1]} " +
                    $"BRUTES {alive[2]})  DPS {dps}  TOUGHEST {toughest}";
            }
            hudHash = Harness.HashText(hudHash, hudText);

            // ---- Render: cull first, sort only the units on screen ----
            renderer.Camera = scenario.PlayerPath[frame];
            int units = 0;
            EnsureUnitCapacity(enemyCount + 1 + turretCount);
            for (int i = 0; i < enemyCount; i++)
                if (OnScreen(playerX, playerY, enemyX[i], enemyY[i])) unitKeys[units++] = UnitKey(enemyY[i], i);
            unitKeys[units++] = UnitKey(playerY, -1); // the camera is on the player: always on screen
            for (int t = 0; t < turretCount; t++)
                if (OnScreen(playerX, playerY, turretX[t], turretY[t])) unitKeys[units++] = UnitKey(turretY[t], -2 - t);
            SortUnits(units, playerY - Renderer.ViewHalfHeight);
            for (int u = 0; u < units; u++)
            {
                int slot = (int)(uint)sortedUnitKeys[u] - 8;
                if (slot >= 0) renderer.Draw(Renderer.Units, enemyId[slot], enemyX[slot], enemyY[slot]);
                else if (slot == -1) renderer.Draw(Renderer.Units, -1, playerX, playerY);
                else renderer.Draw(Renderer.Units, slot, turretX[-2 - slot], turretY[-2 - slot]);
            }
            for (int b = 0; b < bulletCount; b++)
                if (OnScreen(playerX, playerY, bulletX[b], bulletY[b]))
                    renderer.Draw(Renderer.Bullets, bulletId[b], bulletX[b], bulletY[b]);
            for (int p = 0; p < particleCount; p++)
                if (OnScreen(playerX, playerY, particleX[p], particleY[p]))
                    renderer.Draw(Renderer.Particles, particleId[p], particleX[p], particleY[p]);
        }

        // Format the log lines that were kept, oldest first: 200 strings instead of one per event.
        uint logHash = 2166136261;
        int lines = Math.Min(logWritten, Harness.LogLines);
        for (int l = logWritten - lines; l < logWritten; l++)
            logHash = Harness.HashText(logHash, FormatLog(log[l % Harness.LogLines]) + "\n");

        return new MatchReport(
            Harness.Frames, spawned, kills, hitTotal, enemyCount, playerDamage, score,
            nextParticleId, renderer.Drawn, renderer.UnitOrderHash, renderer.AdditiveSum, hudHash, logHash);
    }

    // ---------------------------------------------------------------- helpers

    // A counting sort of the enemy slots into cells. Slots stay in ascending order within a cell.
    static void BuildGrid()
    {
        if (cellOfEnemy.Length < enemyCount)
        {
            int size = enemyId.Length;
            cellOfEnemy = new int[size]; sortedSlot = new int[size]; sortedIndex = new int[size];
            cellXOf = new short[size]; cellYOf = new short[size];
            bodies = new Body[size];
        }
        if (enemyCount == 0) { gridColumns = gridRows = 0; return; }

        // The box around the enemies, in whole cells.
        float minX = float.MaxValue, minY = float.MaxValue, maxX = 0, maxY = 0;
        for (int i = 0; i < enemyCount; i++)
        {
            minX = MathF.Min(minX, enemyX[i]); maxX = MathF.Max(maxX, enemyX[i]);
            minY = MathF.Min(minY, enemyY[i]); maxY = MathF.Max(maxY, enemyY[i]);
        }
        gridLeft = (int)(minX / CellSize); gridTop = (int)(minY / CellSize);
        gridColumns = (int)(maxX / CellSize) - gridLeft + 1;
        gridRows = (int)(maxY / CellSize) - gridTop + 1;
        int cells = gridColumns * gridRows;

        Array.Clear(cellStart, 0, cells + 1);
        for (int i = 0; i < enemyCount; i++)
        {
            int cx = (int)(enemyX[i] / CellSize) - gridLeft, cy = (int)(enemyY[i] / CellSize) - gridTop;
            cellXOf[i] = (short)cx; cellYOf[i] = (short)cy;
            int cell = cy * gridColumns + cx;
            cellOfEnemy[i] = cell;
            cellStart[cell]++;
        }
        int sum = 0;
        for (int c = 0; c <= cells; c++) { sum += cellStart[c]; cellStart[c] = sum; }
        // Now cellStart[c] is where cell c ends. Place from the back, moving each end down, so
        // each cell's slots come out in ascending order and cellStart[c] ends up where cell c begins.
        for (int i = enemyCount - 1; i >= 0; i--)
        {
            int cell = cellOfEnemy[i];
            int n = --cellStart[cell];
            sortedSlot[n] = i;
            sortedIndex[i] = n;
            bodies[n] = new Body
            {
                X = enemyX[i], Y = enemyY[i], Radius = enemyRadius[i],
                CellX = cellXOf[i], CellY = cellYOf[i],
            };
        }
    }

    // Separation for every enemy at once, each overlapping pair visited once. For a pair (a, b) the
    // push on b is exactly minus the push on a (a - b is -(b - a) in floating point, and rounding
    // is symmetric), so we add it to one and subtract it from the other: same fixed-point sums, half
    // the distance checks. Each enemy looks at the rest of its own cell, the cell to its right and the
    // three cells below; the other four neighbours already looked at it.
    static void Separate()
    {
        for (int n = 0; n < enemyCount; n++)
        {
            // The column and row come from BuildGrid: a division per enemy here would cost more than it looks.
            int cx = bodies[n].CellX, cy = bodies[n].CellY;
            int cell = cy * gridColumns + cx;
            // Our cell and the one to its right are next to each other in the sorted order.
            SeparateFrom(n, n + 1, cellStart[cx + 1 < gridColumns ? cell + 2 : cell + 1]);
            if (cy + 1 < gridRows)
            {
                int row = (cy + 1) * gridColumns;
                SeparateFrom(n, cellStart[row + Math.Max(cx - 1, 0)], cellStart[row + Math.Min(cx + 1, gridColumns - 1) + 1]);
            }
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static void SeparateFrom(int n, int start, int end)
    {
        ref var self = ref bodies[n];
        float x = self.X, y = self.Y, radius = self.Radius;
        int pushX = 0, pushY = 0;
        // A span over just this range: the loop runs without bounds checks on contiguous data.
        var others = bodies.AsSpan(start, end - start);
        for (int m = 0; m < others.Length; m++)
        {
            ref var other = ref others[m];
            float dx = x - other.X, dy = y - other.Y;
            float d2 = dx * dx + dy * dy;
            float minDistance = radius + other.Radius;
            if (d2 >= minDistance * minDistance || d2 == 0) continue;
            float dist = MathF.Sqrt(d2);
            float push = (minDistance - dist) / dist;
            int px = (int)MathF.Round(dx * push * 256), py = (int)MathF.Round(dy * push * 256);
            pushX += px; pushY += py;
            other.PushX -= px; other.PushY -= py;
        }
        self.PushX += pushX;
        self.PushY += pushY;
    }

    static bool OnScreen(float cameraX, float cameraY, float x, float y) =>
        MathF.Abs(x - cameraX) <= Renderer.ViewHalfWidth && MathF.Abs(y - cameraY) <= Renderer.ViewHalfHeight;

    // y is never negative (everything is clamped to the arena), so its bits sort like the float.
    // The low half breaks ties: the player is -1 and turret t is -2 - t, like their ids, and enemies
    // use their slot, which sorts like their id because slots are kept in id order.
    static long UnitKey(float y, int slot) => (long)BitConverter.SingleToInt32Bits(y) << 32 | (uint)(slot + 8);

    static void AddBullet(int id, float x, float y, float velocityX, float velocityY, int damage, int life, sbyte source)
    {
        if (bulletCount == bulletId.Length)
        {
            int size = bulletId.Length * 2;
            Array.Resize(ref bulletId, size); Array.Resize(ref bulletDamage, size); Array.Resize(ref bulletLife, size);
            Array.Resize(ref bulletSource, size); Array.Resize(ref bulletX, size); Array.Resize(ref bulletY, size);
            Array.Resize(ref bulletVelocityX, size); Array.Resize(ref bulletVelocityY, size);
        }
        int b = bulletCount++;
        bulletId[b] = id; bulletX[b] = x; bulletY[b] = y; bulletVelocityX[b] = velocityX; bulletVelocityY[b] = velocityY;
        bulletDamage[b] = damage; bulletLife[b] = life; bulletSource[b] = source;
    }

    static void Burst(ref int nextParticleId, int burst, float x, float y, int count)
    {
        if (particleCount + count > particleId.Length)
        {
            int size = Math.Max(particleId.Length * 2, particleCount + count);
            Array.Resize(ref particleId, size); Array.Resize(ref particleLife, size);
            Array.Resize(ref particleX, size); Array.Resize(ref particleY, size);
            Array.Resize(ref particleVelocityX, size); Array.Resize(ref particleVelocityY, size);
        }
        for (int k = 0; k < count; k++)
        {
            float angle = Harness.SparkAngle(burst, k);
            float speed = 2 + k % 3;
            int p = particleCount++;
            particleId[p] = nextParticleId++;
            particleX[p] = x; particleY[p] = y;
            particleVelocityX[p] = MathF.Cos(angle) * speed;
            particleVelocityY[p] = MathF.Sin(angle) * speed;
            particleLife[p] = 18 + k % 7;
        }
    }

    static void WriteLog(int frame, in Hit hit, bool killed)
    {
        log[logWritten++ % Harness.LogLines] = new LogEntry
        {
            Frame = frame, EnemyId = hit.EnemyId, Kind = hit.Kind, Damage = hit.Damage,
            HealthLeft = Math.Max(0, hit.HealthAfter), Source = hit.Source, Killed = killed,
        };
    }

    static string FormatLog(in LogEntry e)
    {
        string source = e.Source < 0 ? "Player" : $"Turret {e.Source + 1}";
        string name = $"{KindName[e.Kind]} #{e.EnemyId}";
        return e.Killed
            ? $"[{e.Frame:D4}] {name} destroyed by {source}"
            : $"[{e.Frame:D4}] {source} hit {name} for {e.Damage} ({e.HealthLeft} HP left)";
    }

    // The HUD's last values, to tell whether the text needs rebuilding.
    static int lastWave, lastHp, lastKills, lastCount, lastDps, lastToughest, lastGrunts, lastRunners, lastBrutes;
    static long lastScore;

    static bool SameHud(int wave, int hp, long score, int kills, ReadOnlySpan<int> alive, int dps, int toughest) =>
        wave == lastWave && hp == lastHp && score == lastScore && kills == lastKills && enemyCount == lastCount &&
        alive[0] == lastGrunts && alive[1] == lastRunners && alive[2] == lastBrutes && dps == lastDps && toughest == lastToughest;

    static void Remember(int wave, int hp, long score, int kills, ReadOnlySpan<int> alive, int dps, int toughest)
    {
        (lastWave, lastHp, lastScore, lastKills, lastCount) = (wave, hp, score, kills, enemyCount);
        (lastGrunts, lastRunners, lastBrutes, lastDps, lastToughest) = (alive[0], alive[1], alive[2], dps, toughest);
    }

    static void EnsureEnemyCapacity(int needed)
    {
        if (needed <= enemyId.Length) return;
        int size = Math.Max(needed, enemyId.Length * 2);
        Array.Resize(ref enemyId, size); Array.Resize(ref enemyHealth, size); Array.Resize(ref enemyCooldown, size);
        Array.Resize(ref enemyKind, size); Array.Resize(ref enemyX, size); Array.Resize(ref enemyY, size);
        Array.Resize(ref enemyRadius, size);
    }

    // Sort the on-screen units by (y, id). A counting sort by whole pixel row does nearly all of
    // the work in two passes; what's left is putting the few units that share a row in order,
    // which an insertion sort does in one pass because nothing is out of place by more than a row.
    // (Whole rows can't reorder anything: the row only grows with y.)
    static void SortUnits(int units, float top)
    {
        if (sortedUnitKeys.Length < unitKeys.Length) sortedUnitKeys = new long[unitKeys.Length];
        Array.Clear(rowStart);
        for (int u = 0; u < units; u++) rowStart[RowOf(unitKeys[u], top)]++;
        int sum = 0;
        for (int r = 0; r < rowStart.Length; r++) { int count = rowStart[r]; rowStart[r] = sum; sum += count; }
        for (int u = 0; u < units; u++) sortedUnitKeys[rowStart[RowOf(unitKeys[u], top)]++] = unitKeys[u];

        for (int u = 1; u < units; u++)
        {
            long key = sortedUnitKeys[u];
            int v = u - 1;
            while (v >= 0 && sortedUnitKeys[v] > key) { sortedUnitKeys[v + 1] = sortedUnitKeys[v]; v--; }
            sortedUnitKeys[v + 1] = key;
        }
    }

    static int RowOf(long key, float top) =>
        Math.Clamp((int)(BitConverter.Int32BitsToSingle((int)(key >> 32)) - top), 0, rowStart.Length - 1);

    static void EnsureUnitCapacity(int needed)
    {
        if (needed > unitKeys.Length) unitKeys = new long[Math.Max(needed, unitKeys.Length * 2)];
    }
}
