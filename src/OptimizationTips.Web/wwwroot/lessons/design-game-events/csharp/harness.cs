// The harness builds a battle and calls Game.Run. It's identical for every level,
// so the timings compare like with like. Setup is not timed; Execute is.

// One shot fired this frame. If the shooter or the target is dead when it happens, it misses.
public readonly record struct Attack(int Attacker, int Target, int Damage, bool Critical);

public sealed class Scenario
{
    public string[] Names { get; init; }        // "Knight 12", "Orc 7"
    public int[] Team { get; init; }            // 0 = the player's army, 1 = the enemy
    public int[] MaxHealth { get; init; }
    public Attack[][] AttacksByFrame { get; init; }
}

// What the game looked like at the end, plus checksums of what was on screen.
public sealed class Report
{
    public int Hits, Kills, Respawns, Toasts, LogLines;
    public int[] Gold = new int[2];
    public int[] Items = new int[2];
    public int[] Sounds = new int[Harness.SoundNames.Length];
    public int[] AchievementFrames = Enumerable.Repeat(-1, Harness.AchievementNames.Length).ToArray();
    public long BarChecksum, LogChecksum;   // health bars and the visible log, every 30th frame
    public string Mvp;
    public long MvpDamage;
}

public static class Harness
{
    // Game rules: the same in every level.
    public const int Frames = 120;               // 2 seconds at 60 frames per second
    public const int SampleEvery = 30;           // "screenshot" the HUD on frames 29, 59, 89, 119
    public const int RespawnFrames = 45;         // a dead unit comes back this many frames later
    public const int PlayerTeam = 0;
    public const int LogCapacity = 100;          // scrollback of the combat log
    public const int VisibleLogLines = 8;        // lines the log window shows
    public const int VoicesPerSound = 4;         // the mixer plays a sound at most 4 times per frame

    public static readonly string[] SoundNames = { "hit", "crit", "death", "fanfare" };

    // Achievements (all for the player's team).
    public static readonly string[] AchievementNames =
        { "First Blood", "Heavy Hitter", "Massacre", "Centurion", "Prospector", "Hoarder" };
    public const int HeavyHitterDamage = 40;     // one hit of 40 or more
    public const int MassacreKills = 6;          // 6 kills in a single frame
    public const int CenturionKills = 100;       // 100 kills in total
    public const int ProspectorGold = 3000;      // 3,000 gold
    public const int HoarderItems = 30;          // 30 items

    // size = units on the battlefield, half per team. Every frame size / 2 shots are fired,
    // and each team focuses its fire on size / 40 enemies at a time (a new set every 4 frames).
    public static Scenario Setup(int size)
    {
        var random = new Random(42);
        int half = size / 2;
        var names = new string[size];
        var team = new int[size];
        var maxHealth = new int[size];
        for (int i = 0; i < size; i++)
        {
            team[i] = i < half ? 0 : 1;
            names[i] = i < half ? $"Knight {i + 1}" : $"Orc {i - half + 1}";
            maxHealth[i] = 300 + 50 * random.Next(0, 13);
        }

        int focusSize = Math.Max(8, size / 40);
        var focus = new[] { new int[focusSize], new int[focusSize] };
        var attacks = new Attack[Frames][];
        for (int frame = 0; frame < Frames; frame++)
        {
            if (frame % 4 == 0)
                for (int t = 0; t < 2; t++)
                    for (int k = 0; k < focusSize; k++)
                        focus[t][k] = (t == 0 ? half : 0) + random.Next(half);

            var shots = new Attack[size / 2];
            for (int j = 0; j < shots.Length; j++)
            {
                int attacker = random.Next(size);
                int target = focus[team[attacker]][random.Next(focusSize)];
                bool critical = random.Next(10) == 0;
                int damage = random.Next(5, 21) * (critical ? 2 : 1);
                shots[j] = new Attack(attacker, target, damage, critical);
            }
            attacks[frame] = shots;
        }

        return new Scenario { Names = names, Team = team, MaxHealth = maxHealth, AttacksByFrame = attacks };
    }

    public static Report Execute(Scenario scenario) => Game.Run(scenario);

    public static bool IsSampleFrame(int frame) => frame % SampleEvery == SampleEvery - 1;

    // A deterministic string hash (string.GetHashCode is randomized per process).
    public static long Mix(long checksum, string text)
    {
        unchecked
        {
            long h = checksum;
            foreach (char c in text) h = (h ^ c) * 1099511628211L;
            return h;
        }
    }

    public static long Mix(long checksum, long value) => unchecked(checksum * 31 + value);

    public static string Describe(Report r)
    {
        var achievements = string.Join(", ", Harness.AchievementNames.Select((name, i) =>
            r.AchievementFrames[i] < 0 ? $"{name} -" : $"{name} @{r.AchievementFrames[i]}"));
        return $"{Frames} frames, {r.Hits} hits, {r.Kills} kills, {r.Respawns} respawns, " +
               $"gold {r.Gold[0]}/{r.Gold[1]}, items {r.Items[0]}/{r.Items[1]}, " +
               $"sounds {string.Join("/", r.Sounds)}, {r.Toasts} toasts, " +
               $"log {r.LogLines} lines #{r.LogChecksum & 0xFFFFFFFF:X8}, bars #{r.BarChecksum & 0xFFFFFFFF:X8}, " +
               $"MVP {r.Mvp} ({r.MvpDamage} dmg), achievements: {achievements}";
    }
}
