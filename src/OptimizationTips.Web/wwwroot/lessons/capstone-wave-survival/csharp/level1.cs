// ================================================================ entities and components

// Enemies are built from components, Unity-style: each frame every component gets Update, then
// (after every enemy has updated) LateUpdate.
public abstract class Component
{
    public virtual void Update(Enemy owner, Game game) { }
    public virtual void LateUpdate(Enemy owner, Game game) { }
}

public sealed class Enemy
{
    public int Id;
    public EnemyKind Kind;
    public Vec2 Position, Velocity;
    public float Radius, Speed;
    public int Health, MaxHealth;
    public readonly List<Component> Components = new();

    public bool IsDead => Health <= 0;
    public string Name => $"{Kind} #{Id}";

    public static Enemy Create(int id, Spawn spawn)
    {
        var enemy = new Enemy { Id = id, Kind = spawn.Kind, Position = spawn.Position };
        (enemy.Radius, enemy.Speed, enemy.MaxHealth) = spawn.Kind switch
        {
            EnemyKind.Grunt => (9f, 2.2f, 30),
            EnemyKind.Runner => (7f, 3.4f, 15),
            _ => (16f, 1.3f, 120),
        };
        enemy.Health = enemy.MaxHealth;

        enemy.Components.Add(new SteeringComponent());
        enemy.Components.Add(new MeleeComponent());
        if (spawn.Kind == EnemyKind.Brute) enemy.Components.Add(new RegenerationComponent());
        enemy.Components.Add(new MoverComponent());
        return enemy;
    }
}

// Head for the nearest target (the player or a turret), and don't overlap other enemies.
public sealed class SteeringComponent : Component
{
    public override void Update(Enemy owner, Game game)
    {
        var target = game.Targets().OrderBy(t => Vec2.DistanceSquared(t, owner.Position)).First();
        var toTarget = target - owner.Position;
        float length = toTarget.Length();
        var velocity = length > 0 ? toTarget * (owner.Speed / length) : Vec2.Zero;

        // Push apart from every enemy we overlap. The push is summed in fixed point (1/256 px),
        // so it's bit-identical whatever order the others are visited in (lockstep multiplayer).
        var position = owner.Position;
        float radius = owner.Radius;
        int pushX = 0, pushY = 0;
        foreach (var other in game.Enemies)
        {
            if (other == owner) continue;
            float dx = position.X - other.Position.X, dy = position.Y - other.Position.Y;
            float d2 = dx * dx + dy * dy;
            float minDistance = radius + other.Radius;
            if (d2 >= minDistance * minDistance || d2 == 0) continue;
            float d = MathF.Sqrt(d2);
            float push = (minDistance - d) / d;
            pushX += (int)MathF.Round(dx * push * 256);
            pushY += (int)MathF.Round(dy * push * 256);
        }
        owner.Velocity = velocity + new Vec2(pushX, pushY) / 256f;
    }
}

// Hit the player when touching them, at most once every half second.
public sealed class MeleeComponent : Component
{
    int cooldown;

    public override void Update(Enemy owner, Game game)
    {
        if (cooldown > 0) { cooldown--; return; }
        float reach = owner.Radius + Harness.PlayerRadius;
        if (Vec2.DistanceSquared(owner.Position, game.Player) < reach * reach)
        {
            game.PlayerDamage += owner.Kind == EnemyKind.Brute ? 3 : 1;
            cooldown = 30;
        }
    }
}

// Brutes heal a little every half second.
public sealed class RegenerationComponent : Component
{
    public override void Update(Enemy owner, Game game)
    {
        if (game.Frame % 30 == 0) owner.Health = Math.Min(owner.MaxHealth, owner.Health + 2);
    }
}

public sealed class MoverComponent : Component
{
    public override void LateUpdate(Enemy owner, Game game) =>
        owner.Position = Vec2.Clamp(owner.Position + owner.Velocity, Vec2.Zero, new Vec2(Harness.ArenaSize, Harness.ArenaSize));
}

public sealed class Bullet
{
    public int Id;
    public Vec2 Position, Velocity;
    public float Radius = 4;
    public int Damage, Life;
    public string Source;
}

public sealed class Particle
{
    public int Id;
    public Vec2 Position, Velocity;
    public int Life;
}

public sealed record HitEvent(int Frame, Enemy Enemy, int Damage, string Source);

// ================================================================ the game

public sealed class Game
{
    public int Frame;
    public Vec2 Player;
    public Vec2[] Turrets;
    public int PlayerDamage;

    public readonly List<Enemy> Enemies = new();
    public readonly List<Bullet> Bullets = new();
    public List<Particle> Particles = new();
    public int NextBulletId, NextParticleId;

    // Gameplay events: systems subscribe to what they care about.
    public event Action<HitEvent> EnemyHit;
    public event Action<HitEvent> EnemyKilled;

    public IEnumerable<Vec2> Targets()
    {
        yield return Player;
        foreach (var turret in Turrets) yield return turret;
    }

    public void RaiseHit(HitEvent e) => EnemyHit?.Invoke(e);
    public void RaiseKilled(HitEvent e) => EnemyKilled?.Invoke(e);
}

public sealed class Weapons
{
    const float TurretRange = 450;

    public void Fire(Game game)
    {
        // The player's gun: a ring of 8 bullets every 3 frames, slowly rotating.
        if (game.Frame % 3 == 0)
        {
            for (int k = 0; k < 8; k++)
            {
                float angle = game.Frame * 0.05f + k * (MathF.Tau / 8);
                game.Bullets.Add(new Bullet
                {
                    Id = game.NextBulletId++, Position = game.Player,
                    Velocity = new Vec2(MathF.Cos(angle), MathF.Sin(angle)) * 9,
                    Damage = 6, Life = 70, Source = "Player",
                });
            }
        }

        // Each turret shoots at the nearest enemy in range every 6 frames.
        if (game.Frame % 6 == 0)
        {
            for (int t = 0; t < game.Turrets.Length; t++)
            {
                var turret = game.Turrets[t];
                var target = game.Enemies
                    .Where(e => !e.IsDead && Vec2.DistanceSquared(e.Position, turret) < TurretRange * TurretRange)
                    .OrderBy(e => Vec2.DistanceSquared(e.Position, turret))
                    .FirstOrDefault();
                if (target == null || target.Position == turret) continue;
                game.Bullets.Add(new Bullet
                {
                    Id = game.NextBulletId++, Position = turret,
                    Velocity = Vec2.Normalize(target.Position - turret) * 11,
                    Damage = 10, Life = 60, Source = $"Turret {t + 1}",
                });
            }
        }
    }
}

public sealed class Physics
{
    public void UpdateBullets(Game game)
    {
        foreach (var bullet in game.Bullets)
        {
            bullet.Position += bullet.Velocity;
            bullet.Life--;
        }

        // Every bullet against every enemy; a bullet hits the first enemy it overlaps.
        foreach (var bullet in game.Bullets)
        {
            if (bullet.Life <= 0) continue;
            foreach (var enemy in game.Enemies)
            {
                if (enemy.IsDead) continue;
                float reach = bullet.Radius + enemy.Radius;
                if (Vec2.DistanceSquared(bullet.Position, enemy.Position) >= reach * reach) continue;

                enemy.Health -= bullet.Damage;
                bullet.Life = 0;
                var hit = new HitEvent(game.Frame, enemy, bullet.Damage, bullet.Source);
                game.RaiseHit(hit);
                if (enemy.IsDead) game.RaiseKilled(hit);
                break;
            }
        }

        game.Bullets.RemoveAll(b => b.Life <= 0);
        game.Enemies.RemoveAll(e => e.IsDead);
    }
}

// ================================================================ systems that listen to events

public sealed class ScoreKeeper
{
    public long Score;
    public int Hits, Kills;
    public readonly List<(int Frame, int Damage)> DamageHistory = new();

    public ScoreKeeper(Game game)
    {
        game.EnemyHit += e => { Score += e.Damage; Hits++; DamageHistory.Add((e.Frame, e.Damage)); };
        game.EnemyKilled += e => { Kills++; Score += e.Enemy.MaxHealth; };
    }
}

public sealed class CombatLog
{
    public readonly List<string> Lines = new();

    public CombatLog(Game game)
    {
        game.EnemyHit += e => Add($"[{e.Frame:D4}] {e.Source} hit {e.Enemy.Name} for {e.Damage} ({Math.Max(0, e.Enemy.Health)} HP left)");
        game.EnemyKilled += e => Add($"[{e.Frame:D4}] {e.Enemy.Name} destroyed by {e.Source}");
    }

    void Add(string line)
    {
        Lines.Add(line);
        if (Lines.Count > Harness.LogLines) Lines.RemoveAt(0);
    }
}

public sealed class ParticleSpawner
{
    int sequence;

    public ParticleSpawner(Game game)
    {
        game.EnemyHit += e => Burst(game, e.Enemy.Position, 8);
        game.EnemyKilled += e => Burst(game, e.Enemy.Position, 24);
    }

    void Burst(Game game, Vec2 at, int count)
    {
        int burst = sequence++;
        for (int k = 0; k < count; k++)
        {
            float angle = Harness.SparkAngle(burst, k);
            game.Particles.Add(new Particle
            {
                Id = game.NextParticleId++, Position = at,
                Velocity = new Vec2(MathF.Cos(angle), MathF.Sin(angle)) * (2 + k % 3),
                Life = 18 + k % 7,
            });
        }
    }

    public static void Update(Game game)
    {
        foreach (var p in game.Particles)
        {
            p.Position += p.Velocity;
            p.Velocity *= 0.92f;
            p.Life--;
        }
        game.Particles = game.Particles.Where(p => p.Life > 0).ToList();
    }
}

public sealed class Hud
{
    public uint Hash = 2166136261;

    public void Update(Game game, ScoreKeeper score)
    {
        var counts = game.Enemies.GroupBy(e => e.Kind).ToDictionary(g => g.Key, g => g.Count());
        int dps = score.DamageHistory.Where(h => h.Frame > game.Frame - 60).Sum(h => h.Damage);
        int toughest = game.Enemies.Count == 0 ? 0 : game.Enemies.OrderByDescending(e => e.Health).First().Health;

        string text =
            $"WAVE {game.Frame / Harness.WaveInterval + 1}  HP {Math.Max(0, 1000 - game.PlayerDamage)}/1000  SCORE {score.Score:N0}  KILLS {score.Kills}  " +
            $"ENEMIES {game.Enemies.Count} (GRUNTS {counts.GetValueOrDefault(EnemyKind.Grunt)} RUNNERS {counts.GetValueOrDefault(EnemyKind.Runner)} " +
            $"BRUTES {counts.GetValueOrDefault(EnemyKind.Brute)})  DPS {dps}  TOUGHEST {toughest}";
        Hash = Harness.HashText(Hash, text);
    }
}

public readonly record struct Sprite(int Layer, int Id, float X, float Y);

public static class RenderPrep
{
    public static void Draw(Game game, Renderer renderer)
    {
        renderer.Camera = game.Player;
        var sprites = new List<Sprite>();
        foreach (var e in game.Enemies) sprites.Add(new Sprite(Renderer.Units, e.Id, e.Position.X, e.Position.Y));
        sprites.Add(new Sprite(Renderer.Units, -1, game.Player.X, game.Player.Y));
        for (int t = 0; t < game.Turrets.Length; t++)
            sprites.Add(new Sprite(Renderer.Units, -2 - t, game.Turrets[t].X, game.Turrets[t].Y));
        foreach (var b in game.Bullets) sprites.Add(new Sprite(Renderer.Bullets, b.Id, b.Position.X, b.Position.Y));
        foreach (var p in game.Particles) sprites.Add(new Sprite(Renderer.Particles, p.Id, p.Position.X, p.Position.Y));

        foreach (var s in sprites.OrderBy(s => s.Layer).ThenBy(s => s.Y).ThenBy(s => s.Id))
            renderer.Draw(s.Layer, s.Id, s.X, s.Y);
    }
}

// ================================================================ the frame loop

public static class Solution
{
    public static MatchReport Run(Scenario scenario, Renderer renderer)
    {
        var game = new Game { Turrets = scenario.Turrets };
        var score = new ScoreKeeper(game);
        var log = new CombatLog(game);
        new ParticleSpawner(game);
        var weapons = new Weapons();
        var physics = new Physics();
        var hud = new Hud();
        int spawned = 0;

        for (int frame = 0; frame < Harness.Frames; frame++)
        {
            game.Frame = frame;
            game.Player = scenario.PlayerPath[frame];
            foreach (var spawn in scenario.SpawnsByFrame[frame])
                game.Enemies.Add(Enemy.Create(spawned++, spawn));

            foreach (var enemy in game.Enemies)
                foreach (var component in enemy.Components)
                    component.Update(enemy, game);
            foreach (var enemy in game.Enemies)
                foreach (var component in enemy.Components)
                    component.LateUpdate(enemy, game);

            weapons.Fire(game);
            physics.UpdateBullets(game);
            ParticleSpawner.Update(game);
            hud.Update(game, score);
            RenderPrep.Draw(game, renderer);
        }

        uint logHash = 2166136261;
        foreach (var line in log.Lines) logHash = Harness.HashText(logHash, line + "\n");

        return new MatchReport(
            Harness.Frames, spawned, score.Kills, score.Hits, game.Enemies.Count, game.PlayerDamage, score.Score,
            game.NextParticleId, renderer.Drawn, renderer.UnitOrderHash, renderer.AdditiveSum, hud.Hash, logHash);
    }
}
