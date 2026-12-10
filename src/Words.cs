using Meitou.Data.World;
using RaidCommander.Brain;

namespace RaidCommander;

/// <summary>Every message the mod posts. Plain, short, in the game's tone. English only in v1.</summary>
public static class Words
{
    public static string Weather(WeatherAffecting kind) => kind switch
    {
        WeatherAffecting.Acid => "acid rain",
        WeatherAffecting.Gas => "gas",
        WeatherAffecting.Burning => "burning wind",
        _ => "bad weather",
    };

    /// <summary>
    /// The message for a stage change, or null when the change says nothing (the game posts its own end messages too). <paramref name="breach"/>: how a
    /// siege got in; <paramref name="weatherCleared"/>: a raid leaving its weather wait does so because the weather let up (not because the caution
    /// setting was turned off).
    /// </summary>
    public static string? OnChange(Stage from, Decision d, string army, string town, string weather, WayIn way, bool capture, Breach breach = Breach.None,
        bool weatherCleared = true) => d.Next switch
    {
        Stage.WeatherWait => $"{army} halts to wait out the {weather} before reaching {town}.",
        Stage.March when from == Stage.WeatherWait => weatherCleared
            ? $"The {weather} lets up and {army} marches on toward {town}."
            : $"{army} marches on toward {town} despite the {weather}.",
        Stage.Muster => $"{army} is gathering outside {town}.",
        Stage.Herald => $"{army} sends its leader forward to {town} with a demand.",
        Stage.Siege when from == Stage.Assault => $"{army} finds {town} shut again and goes back to the siege.",
        Stage.Siege => $"{army} finds {town} shut tight and lays siege. A breach team goes for the {(way == WayIn.Wall ? "wall" : "gate")}.",
        Stage.Assault when from == Stage.Siege => breach switch
        {
            Breach.Gate => $"{army} breaks down the gate of {town}!",
            Breach.Wall => $"{army} breaks through the wall of {town}!",
            _ => $"{army} finds a way into {town}!",
        },
        Stage.Assault => $"{army} attacks {town}!",
        Stage.Overrun => capture ? $"{army} has overrun {town} and is taking your people captive." : $"{army} has overrun {town}.",
        Stage.Withdraw => d.Reason switch
        {
            EndReason.Rout => $"{army} breaks and runs from {town}!",
            EndReason.Losses => $"{army} pulls back from {town} after heavy losses.",
            EndReason.Hopeless => $"{army} sizes up {town} and thinks better of it.",
            EndReason.SiegeGivenUp => $"{army} gives up the siege of {town}.",
            EndReason.WeatherGivenUp => $"{army} turns back: the {weather} won't let up.",
            EndReason.TooLong => $"{army} gives up on {town}.",
            _ => null,
        },
        Stage.Released when d.Reason == EndReason.EmptyBase => $"{army} finds {town} deserted and settles in.",
        _ => null,
    };

    public static string Woken(string army) => $"{army} was attacked and fights back!";
}
