namespace RaidCommander.Brain;

/// <summary>How badly a raid is doing: the share of its people lost (down, dead, carried off or caged), the leader going down counting extra.</summary>
public static class Morale
{
    public const float LeaderDownPenalty = 0.15f;

    public static float LossShare(int menStart, int menUp, bool leaderDown)
    {
        if (menStart <= 0) return 0;
        float lost = Math.Clamp(1f - (float)menUp / menStart, 0f, 1f);
        return Math.Min(1f, lost + (leaderDown ? LeaderDownPenalty : 0f));
    }
}
