// The harness for the change request: the same level as before, plus poison.
// A few slimes start the game poisoned, and the poison spreads (see the rules below).
// Setup is not timed; Execute is.

// What the level designer can place. Each prefab is a fixed set of components.
public enum Prefab
{
    Rock,      // scenery: Transform, MeshRenderer, ShadowCaster, Collider
    Windmill,  // decoration: Transform, MeshRenderer, ShadowCaster, AudioSource, Spinner
    Coin,      // pickup: Transform, MeshRenderer, Collider, Spinner
    Bird,      // ambient life: Transform, MeshRenderer, ShadowCaster, AudioSource, Velocity, Mover
    Slime,     // enemy: Transform, MeshRenderer, ShadowCaster, AudioSource, Collider, Velocity,
               //        Health, SpawnPoint, Seeker, Mover, LavaDamage, Regeneration
}

// One thing placed in the level. Fields a prefab doesn't use are zero.
public readonly record struct Placement(
    Prefab Prefab, float X, float Y,
    float VelocityX, float VelocityY,   // Bird
    float SpinSpeed,                    // Windmill, Coin (radians per second)
    float MaxHealth,                    // Slime
    float Acceleration, float MaxSpeed, // Slime
    int Mesh);                          // which model to draw

public readonly record struct LavaPool(float X, float Y, float Radius);

public sealed class Scene
{
    public Placement[] Placements { get; init; }
    public LavaPool[] Lava { get; init; }
    public int[] Poisoned { get; init; }   // placements (all slimes) that start the game poisoned
}

public sealed class Report
{
    public int Entities;
    public int Deaths;      // slimes that died, in lava or of poison (they respawn at their spawn point)
    public int Infected;    // slimes that were ever poisoned, including the ones that started poisoned
    public long Checksum;   // rounded positions, rotations and health, every 60th frame
}

public static class Harness
{
    public const int Frames = 120;          // 2 seconds at 60 frames per second
    public const int SampleEvery = 60;      // checksum on frames 59 and 119
    public const float Dt = 1f / 60f;
    public const float WorldSize = 4000f;   // the level is 4,000 × 4,000 units; birds bounce off the edges
    public const float LavaDps = 150f;      // damage per second while standing in lava
    public const float RegenPerSecond = 4f; // slimes heal slowly
    public const float AggroRadius = 700f;  // slimes chase the player when it comes this close
    public const float Friction = 0.95f;    // otherwise they slow down: velocity kept per frame

    // Poison. A poisoned slime takes PoisonDps damage per second for PoisonFrames frames, after
    // lava and regeneration have had their turn, and is immune once it wears off. Every SpreadEvery
    // frames, after everything has moved, each slime that is still poisoned infects every slime
    // that has never been poisoned within SpreadRadius. A fresh infection starts the next frame.
    public const float PoisonDps = 50f;
    public const int PoisonFrames = 90;
    public const int SpreadEvery = 30;      // frames 29, 59, 89, 119
    public const float SpreadRadius = 80f;

    // The player walks in a big circle around the middle of the map; slimes chase them.
    public static void PlayerPosition(int frame, out float x, out float y)
    {
        float angle = frame * 0.02f;
        x = 2000f + 900f * MathF.Cos(angle);
        y = 2000f + 900f * MathF.Sin(angle);
    }

    // size = things placed in the level. Like most game levels it's mostly scenery:
    // three quarters rocks, trees and fences, one in ten an enemy.
    public static Scene Setup(int size)
    {
        var random = new Random(42);
        var placements = new Placement[size];
        for (int i = 0; i < size; i++)
        {
            float x = random.NextSingle() * WorldSize, y = random.NextSingle() * WorldSize;
            int roll = random.Next(100);
            int mesh = random.Next(40);
            placements[i] = roll switch
            {
                < 75 => new Placement(Prefab.Rock, x, y, 0, 0, 0, 0, 0, 0, mesh),
                < 80 => new Placement(Prefab.Windmill, x, y, 0, 0, 0.5f + random.NextSingle() * 2f, 0, 0, 0, mesh),
                < 85 => new Placement(Prefab.Coin, x, y, 0, 0, 3f + random.NextSingle() * 3f, 0, 0, 0, mesh),
                < 90 => new Placement(Prefab.Bird, x, y,
                    random.NextSingle() * 400f - 200f, random.NextSingle() * 400f - 200f, 0, 0, 0, 0, mesh),
                _ => new Placement(Prefab.Slime, x, y, 0, 0, 0,
                    60f + random.Next(5) * 10f, 80f + random.NextSingle() * 80f, 60f + random.NextSingle() * 60f, mesh),
            };
        }

        var lava = new LavaPool[4];
        for (int i = 0; i < lava.Length; i++)
            lava[i] = new LavaPool(300f + random.NextSingle() * 3400f, 300f + random.NextSingle() * 3400f, 150f + random.NextSingle() * 150f);

        // One slime in a hundred starts poisoned.
        var slimes = Enumerable.Range(0, size).Where(i => placements[i].Prefab == Prefab.Slime).ToArray();
        var poisoned = slimes.Where((_, n) => n % 100 == 0).ToArray();

        return new Scene { Placements = placements, Lava = lava, Poisoned = poisoned };
    }

    public static Report Execute(Scene scene) => Game.Run(scene);

    public static string Describe(Report r) =>
        $"{Frames} frames, {r.Entities} entities, {r.Deaths} deaths, {r.Infected} poisoned, checksum {r.Checksum}";
}
