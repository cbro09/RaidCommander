namespace RaidCommander.Brain;

/// <summary>
/// The commander's rules: pure, so every stage change is unit-tested. The order of the checks matters and is the design:
/// ended stages stay; switched off, ended by the game or unloaded in the fight hands the raid back; too long gives up; in the fight, losses beat
/// everything, then an empty base is overrun; an attack by the player skips the waiting stages; then each stage's own rule.
/// </summary>
public static class Brain
{
    /// <summary>The leader starts gathering this far beyond the gathering ring.</summary>
    public const float MusterArrive = 400;
    /// <summary>Game hours with nobody standing in the base before it counts as overrun (2 game minutes).</summary>
    public const double OverrunHours = 2.0 / 60;
    /// <summary>Game hours the herald waits for the talk before the army goes on.</summary>
    public const double HeraldPatience = 1;
    /// <summary>
    /// Game hours an assault may stand in a base nobody of the player's is in, with nobody fighting, before the raid is handed back to the game (whose
    /// own 4-hour rule then ends it): without this a raid on a base everyone left camped in it until the longest-raid limit, a whole game day.
    /// </summary>
    public const double EmptyBaseHours = 1;
    /// <summary>
    /// Game hours an assault lasts at least before it turns back into a siege (3 game minutes): a defender stepping past the walls or a raider on the
    /// gate threshold would otherwise swap the two every look, message and breach stop each time.
    /// </summary>
    public const double MinAssaultHours = 0.05;

    public static Decision Next(in RaidView v, Stage stage, double since, Options o)
    {
        if (stage is Stage.Released or Stage.Withdraw or Stage.Overrun) return Decision.Stay(stage);
        if (!o.Enabled) return new(Stage.Released, RaidAct.None, EndReason.Disabled);
        if (v.Phase == 2) return new(Stage.Released, RaidAct.None, EndReason.EndedByGame);
        if (!v.Loaded) return v.Phase >= 1 ? new(Stage.Released, RaidAct.None, EndReason.Unloaded) : Decision.Stay(stage);
        if (v.CommandStart >= 0 && v.Now - v.CommandStart > o.MaxRaidHours) return new(Stage.Withdraw, RaidAct.Defeat, EndReason.TooLong);

        if (stage is Stage.Assault or Stage.Siege)
        {
            // A hair of slack so 8 of 20 lost counts as 40% (1 - 12/20 lands just under 0.4 in floats).
            float loss = Morale.LossShare(v.MenStart, v.MenUp, v.LeaderDown) + 1e-4f;
            if (loss >= o.RoutAtLosses / 100f) return new(Stage.Withdraw, RaidAct.DefeatAndRout, EndReason.Rout);
            if (loss >= o.WithdrawAtLosses / 100f) return new(Stage.Withdraw, RaidAct.Defeat, EndReason.Losses);
            if (v.DefendersDownSince >= 0 && v.Now - v.DefendersDownSince >= OverrunHours) return new(Stage.Overrun, RaidAct.Victory, EndReason.Overrun);
            if (stage == Stage.Assault && v.EmptyHours >= EmptyBaseHours) return new(Stage.Released, RaidAct.None, EndReason.EmptyBase);
        }

        if (o.WakeOnFirstShot && v.Woken && stage is Stage.March or Stage.WeatherWait or Stage.Muster or Stage.Herald) return Assess(v, o, woken: true);

        bool careful = o.Weather != WeatherCaution.Ignore;
        bool nearBase = v.LeaderToBase <= v.MusterDistance + MusterArrive;
        switch (stage)
        {
            case Stage.March:
                if (careful && v.BadWeatherHere) return new(Stage.WeatherWait);
                if (!nearBase) return Decision.Stay(stage);
                if (careful && v.BadWeatherAhead) return new(Stage.WeatherWait);
                return o.Muster ? new(Stage.Muster) : AfterMuster(v, o);
            case Stage.WeatherWait:
                if (!careful || !v.BadWeatherHere && !v.BadWeatherAhead) return new(Stage.March);
                if (v.Now - since > o.MaxWeatherWaitHours) return new(Stage.Withdraw, RaidAct.Defeat, EndReason.WeatherGivenUp);
                return Decision.Stay(stage);
            case Stage.Muster:
                if (careful && (v.BadWeatherHere || v.BadWeatherAhead)) return new(Stage.WeatherWait);
                return v.AllAtMuster || v.Now - since > o.MusterHours ? AfterMuster(v, o) : Decision.Stay(stage);
            case Stage.Herald:
                // A herald who went down has nobody left to talk for: the army goes on at once instead of waiting out the hour.
                return v.Phase == 1 || v.LeaderDown || v.Announced && !v.TalkPending || v.Now - since > HeraldPatience
                    ? Assess(v, o, woken: false) : Decision.Stay(stage);
            case Stage.Assess:
                return Assess(v, o, v.Woken);
            case Stage.Assault:
                return o.Siege && Shut(v) && v.Now - since >= MinAssaultHours ? new(Stage.Siege) : Decision.Stay(stage);
            case Stage.Siege:
                // Only a way in that reads open ends the siege: a look that cannot tell (the way can't be read for a moment) changes nothing.
                if (v.Way == WayIn.Open || v.RaidersInside > 0) return new(Stage.Assault);
                return v.Now - since > o.SiegeHours ? new(Stage.Withdraw, RaidAct.Defeat, EndReason.SiegeGivenUp) : Decision.Stay(stage);
        }
        return Decision.Stay(stage);
    }

    /// <summary>The base is walled shut against the raid: no way in from the gathering spot, and nobody of the raid already inside the walls.</summary>
    static bool Shut(in RaidView v) => v.Way is WayIn.Gate or WayIn.Wall && v.RaidersInside == 0;

    /// <summary>After gathering: the herald when the raid has a demand to give, the talk has not happened yet and its leader can walk up, else straight to the size-up.</summary>
    static Decision AfterMuster(in RaidView v, Options o) =>
        o.Herald && v.HasAnnouncement && v.Phase == 0 && !v.LeaderDown && !v.Announced ? new(Stage.Herald) : Assess(v, o, woken: false);

    /// <summary>The size-up: hopeless turns back (never when the player attacked first); walled shut lays siege; else assault. Starts the game's assault phase when still marching.</summary>
    static Decision Assess(in RaidView v, Options o, bool woken)
    {
        if (o.SizeUp && !woken && v.DefendersUp > 0 && v.DefendersUp >= o.HopelessRatio * Math.Max(1, v.MenUp))
            return new(Stage.Withdraw, RaidAct.Defeat, EndReason.Hopeless);
        var act = v.Phase == 0 ? RaidAct.StartAssault : RaidAct.None;
        return new(o.Siege && Shut(v) ? Stage.Siege : Stage.Assault, act);
    }
}
