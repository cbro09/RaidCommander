namespace RaidCommander.Brain;

/// <summary>Where a commanded raid is in its plan. Saved by number: add new stages at the end, never renumber.</summary>
public enum Stage : byte { March = 0, WeatherWait = 1, Muster = 2, Herald = 3, Assess = 4, Assault = 5, Siege = 6, Overrun = 7, Withdraw = 8, Released = 9 }

/// <summary>How the raiders can get from their gathering spot to the defenders.</summary>
public enum WayIn : byte { Unknown = 0, Open = 1, Gate = 2, Wall = 3 }

/// <summary>Why a raid stopped being commanded. Saved by number: add at the end.</summary>
public enum EndReason : byte
{
    None = 0, Losses = 1, Rout = 2, Hopeless = 3, SiegeGivenUp = 4, WeatherGivenUp = 5, TooLong = 6, Overrun = 7, EndedByGame = 8, Unloaded = 9, Disabled = 10,
    /// <summary>The base it was sent against no longer exists (handed back to the game).</summary>
    TargetLost = 11,
    /// <summary>It stood in the base with nobody of the player's there and nobody fighting (handed back to the game's own 4-hour rule).</summary>
    EmptyBase = 12,
    /// <summary>Commanding it threw (a mod fault, logged): handed back to the game rather than ending the game's tick.</summary>
    Fault = 13,
}

/// <summary>How a siege ended in a way in, for the message. Saved by number: add at the end.</summary>
public enum Breach : byte { None = 0, Gate = 1, Wall = 2 }

/// <summary>What the game side does on a stage change.</summary>
public enum RaidAct : byte { None, StartAssault, Victory, Defeat, DefeatAndRout }

/// <summary>The brain's answer: the next stage, what to do on the way there, and why the raid ended (when it did).</summary>
public readonly record struct Decision(Stage Next, RaidAct Act = RaidAct.None, EndReason Reason = EndReason.None)
{
    public static Decision Stay(Stage stage) => new(stage);
}

/// <summary>
/// One look at a commanded raid, made by <c>Game/Reader</c> in a serial step. Plain values only, so the brain is tested without a game.
/// Distances are XZ world units (10 = 1 m), times are game hours.
/// </summary>
public readonly record struct RaidView
{
    public double Now { get; init; }
    /// <summary>When the commander first saw the raid loaded near the player (-1: not yet; the raid-length limit counts from here, not from its start far away).</summary>
    public double CommandStart { get; init; }
    /// <summary>The game's campaign phase: 0 travel, 1 at the target, 2 ended.</summary>
    public int Phase { get; init; }
    /// <summary>The leader squad is in the world (near the player's people).</summary>
    public bool Loaded { get; init; }
    public float LeaderToBase { get; init; }
    /// <summary>From the base centre to the gathering spot.</summary>
    public float MusterDistance { get; init; }
    /// <summary>Every squad that still has someone standing is within 150 m of the gathering spot, and none of the raid is still out of sight (unloaded).</summary>
    public bool AllAtMuster { get; init; }
    public bool HasAnnouncement { get; init; }
    /// <summary>The leader has said the demand.</summary>
    public bool Announced { get; init; }
    /// <summary>The demand's talk is still open.</summary>
    public bool TalkPending { get; init; }
    /// <summary>
    /// Damaging weather where the leader stands, hurting enough of the army (the caution setting decides how many). While the raid waits out weather:
    /// at the spot where it halted, so it does not march back into the same storm it is sheltering from.
    /// </summary>
    public bool BadWeatherHere { get; init; }
    /// <summary>The same at the gathering spot.</summary>
    public bool BadWeatherAhead { get; init; }
    public WayIn Way { get; init; }
    /// <summary>The most raiders counted so far, and how many stand now.</summary>
    public int MenStart { get; init; }
    public int MenUp { get; init; }
    public bool LeaderDown { get; init; }
    /// <summary>The player's characters standing inside the base.</summary>
    public int DefendersUp { get; init; }
    /// <summary>The player attacked one of the raid's people since the last look.</summary>
    public bool Woken { get; init; }
    /// <summary>Since when nobody of the player's has stood in the base while at least one lay there (-1: someone stands, or nobody is there).</summary>
    public double DefendersDownSince { get; init; }
    /// <summary>
    /// Standing raiders already inside the walls: with an open way to a defender while the gathering spot has none (the gate was shut behind them).
    /// Only counted while the way in reads <see cref="WayIn.Gate"/> or <see cref="WayIn.Wall"/>.
    /// </summary>
    public int RaidersInside { get; init; }
    /// <summary>During the assault: game hours that nobody of the player's has been in the base (standing or down) and no raider has fought (0: not so).</summary>
    public double EmptyHours { get; init; }
}
