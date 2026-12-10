using System.Runtime.CompilerServices;
using Meitou.Modding;

namespace RaidCommander;

/// <summary>How careful a raid is about damaging weather.</summary>
public enum WeatherCaution { Ignore, Careful, VeryCareful }

/// <summary>What happens to the player's downed people when a raid wins.</summary>
public enum RaidOutcome { Vanilla, Captives, CaptivesNeverKilled }

/// <summary>
/// The settings as the simulation reads them: one immutable copy, replaced whole when the player changes a setting (window thread). The system copies
/// <see cref="Current"/> once a tick in its serial Inputs step.
/// </summary>
public sealed record Options
{
    internal static volatile Options Current = new();

    public bool Enabled { get; init; } = true;
    public bool WakeOnFirstShot { get; init; } = true;
    public WeatherCaution Weather { get; init; } = WeatherCaution.Careful;
    public double MaxWeatherWaitHours { get; init; } = 12;
    public bool Muster { get; init; } = true;
    /// <summary>The gathering spot's distance from the base centre, in base radii.</summary>
    public double MusterDistance { get; init; } = 1.3;
    /// <summary>Game hours the raid waits for its stragglers at the gathering spot.</summary>
    public double MusterHours { get; init; } = 1;
    public bool Herald { get; init; } = true;
    public bool SizeUp { get; init; } = true;
    /// <summary>The raid turns back when the base's standing defenders are at least this many times its standing people.</summary>
    public double HopelessRatio { get; init; } = 2;
    public bool Siege { get; init; } = true;
    public double SiegeHours { get; init; } = 6;
    public int BreachTeam { get; init; } = 5;
    public int WithdrawAtLosses { get; init; } = 40;
    public int RoutAtLosses { get; init; } = 70;
    public RaidOutcome Outcome { get; init; } = RaidOutcome.CaptivesNeverKilled;
    public bool Messages { get; init; } = true;
    public double MaxRaidHours { get; init; } = 24;

    /// <summary>For the log.</summary>
    public string Describe() =>
        !Enabled ? "off"
        : $"weather {Weather}, gather {(Muster ? $"at {MusterDistance:0.0}x, up to {MusterHours:0.##} h" : "off")}, herald {OnOff(Herald)}, size-up {(SizeUp ? $"at {HopelessRatio:0.#}x" : "off")}, "
        + $"siege {(Siege ? $"{SiegeHours:0.#} h, team {BreachTeam}" : "off")}, pull back at {WithdrawAtLosses}%, run at {RoutAtLosses}%, one shot wakes {OnOff(WakeOnFirstShot)}, "
        + $"win: {Outcome switch { RaidOutcome.Vanilla => "as the base game", RaidOutcome.Captives => "captives", _ => "captives, never kill" }}";

    static string OnOff(bool b) => b ? "on" : "off";
}

/// <summary>
/// Raid Commander's group on Settings &gt; Mod settings (<c>ModContext.AddSettings</c>). The property names are the saved keys: renaming one loses the
/// player's value. Lists are strings with <c>Options</c> so the page shows plain words.
/// </summary>
public sealed class SettingsPage
{
    internal static readonly string[] WeatherChoices = ["Ignore", "Careful", "Very careful"];
    internal static readonly string[] OutcomeChoices = ["As the base game", "They take captives", "They take captives, never kill"];

    [Setting("Raid Commander on", Hint = "Off: raids behave as in the base game.")]
    public bool Enabled { get; set; } = true;

    [Setting("One shot wakes the whole raid", Hint = "Attack anyone of a raid and all of it turns on you: no more free first shots.")]
    public bool WakeOnFirstShot { get; set; } = true;

    [Setting("Weather caution", Options = new[] { "Ignore", "Careful", "Very careful" },
        Hint = "Careful: a raid waits out acid rain, gas or burning wind when it would hurt half its people. Very careful: a fifth.")]
    public string Weather { get; set; } = "Careful";

    [Setting("Longest weather wait (hours)", Min = 1, Max = 48, Step = 1, Hint = "After this, a raid held up by bad weather turns back.")]
    public double MaxWeatherWaitHours { get; set; } = 12;

    [Setting("Gather before attacking", Hint = "The raid stops outside your base and waits for its stragglers.")]
    public bool Muster { get; set; } = true;

    [Setting("Gathering distance (x base size)", Min = 1.1, Max = 2.5, Step = 0.1, Hint = "How far from your base's centre they gather, in base radii.")]
    public double MusterDistance { get; set; } = 1.3;

    [Setting("Longest gathering wait (hours)", Min = 0.25, Max = 4, Step = 0.25,
        Hint = "How long the raid waits outside for its stragglers before it goes on without them.")]
    public double MusterHours { get; set; } = 1;

    [Setting("Herald comes forward", Hint = "The leader walks up to give the raid's demand while the army waits outside.")]
    public bool Herald { get; set; } = true;

    [Setting("Raids size up your base", Hint = "A raid clearly outnumbered by your standing people turns back before attacking.")]
    public bool SizeUp { get; set; } = true;

    [Setting("Turn back when outnumbered (x)", Min = 1, Max = 5, Step = 0.5, Hint = "They turn back when your people outnumber them this many times.")]
    public double HopelessRatio { get; set; } = 2;

    [Setting("Siege walled bases", Hint = "With no way in, a breach team goes for a gate or a wall while the rest wait outside.")]
    public bool Siege { get; set; } = true;

    [Setting("Siege lasts up to (hours)", Min = 1, Max = 48, Step = 1)]
    public double SiegeHours { get; set; } = 6;

    [Setting("Breach team size", Min = 1, Max = 8, Step = 1)]
    public int BreachTeam { get; set; } = 5;

    [Setting("Pull back at losses (%)", Min = 10, Max = 90, Step = 5,
        Hint = "Share of the raid down, dead or taken before it pulls back. Its leader going down counts as 15% more.")]
    public int WithdrawAtLosses { get; set; } = 40;

    [Setting("Run away at losses (%)", Min = 20, Max = 100, Step = 5, Hint = "Share of the raid lost before the rest run for it.")]
    public int RoutAtLosses { get; set; } = 70;

    [Setting("When raiders win", Options = new[] { "As the base game", "They take captives", "They take captives, never kill" },
        Hint = "A raid wins when nobody in your base is left standing. Captives are carried to a cage in one of the raiders' towns. Never kill: nobody dies in a raid or as its captive.")]
    public string Outcome { get; set; } = "They take captives, never kill";

    [Setting("Messages", Hint = "Say what each raid is doing: gathering, waiting out weather, laying siege, pulling back.")]
    public bool Messages { get; set; } = true;

    [Setting("Longest raid (hours)", Min = 6, Max = 72, Step = 1, Hint = "A raid still going after this gives up.")]
    public double MaxRaidHours { get; set; } = 24;

    public Options ToOptions() => new()
    {
        Enabled = Enabled, WakeOnFirstShot = WakeOnFirstShot, MaxWeatherWaitHours = MaxWeatherWaitHours, Muster = Muster, MusterDistance = MusterDistance,
        MusterHours = MusterHours,
        Herald = Herald, SizeUp = SizeUp, HopelessRatio = HopelessRatio, Siege = Siege, SiegeHours = SiegeHours, BreachTeam = BreachTeam,
        WithdrawAtLosses = WithdrawAtLosses, RoutAtLosses = RoutAtLosses, Messages = Messages, MaxRaidHours = MaxRaidHours,
        Weather = Array.IndexOf(WeatherChoices, Weather) switch { 0 => WeatherCaution.Ignore, 2 => WeatherCaution.VeryCareful, _ => WeatherCaution.Careful },
        Outcome = Array.IndexOf(OutcomeChoices, Outcome) switch { 0 => RaidOutcome.Vanilla, 1 => RaidOutcome.Captives, _ => RaidOutcome.CaptivesNeverKilled },
    };

    /// <summary>Registers the page (saved values are set before AddSettings returns) and keeps <see cref="Options.Current"/> in step. Null on a game without the page.</summary>
    public static Options? Register(ModContext c)
    {
        try { return RegisterNative(c); }
        catch (Exception e) when (e is MissingMethodException or TypeLoadException or MissingFieldException or ArgumentException or InvalidOperationException)
        {
            c.LogError($"settings page unavailable ({e.GetType().Name}: {e.Message}): using the defaults");
            return null;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static Options RegisterNative(ModContext c)
    {
        var page = new SettingsPage();
        var group = c.AddSettings(page);
        group.Changed += _ =>
        {
            Options.Current = page.ToOptions();
            RaidCommanderMod.Log($"settings changed: {Options.Current.Describe()}");
        };
        return page.ToOptions();
    }
}
