using System.Numerics;
using RaidCommander.Brain;

namespace RaidCommander.Game;

/// <summary>
/// The commanders in the save's sidecar: a version, then each commander. Factions by record id, so another load order still finds them.
/// Version 2 (Raid Commander 1.1) adds the target base, the end of the no-death window, the weather halt spot, the empty-base timer and the breach;
/// version 1 saves still load (those start unknown). A save of a newer version gives none.
/// </summary>
public static class SaveFile
{
    internal const int Version = 2;

    public static void Write(Stream stream, IReadOnlyCollection<Commander> commanders, Func<int, string> factionId)
    {
        using var w = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        w.Write(Version);
        w.Write(commanders.Count);
        foreach (var c in commanders)
        {
            w.Write(factionId(c.Faction)); w.Write(c.InstanceId); w.Write(c.CampaignId);
            w.Write((byte)c.Stage); w.Write(c.StageSince); w.Write(c.CommandStart); w.Write(c.MenStart); w.Write(c.Woken); w.Write(c.DefendersDownSince);
            w.Write(c.Outward.X); w.Write(c.Outward.Y); w.Write(c.Muster.X); w.Write(c.Muster.Y); w.Write(c.HasMuster); w.Write(c.Won); w.Write((byte)c.Reason);
            // version 2
            w.Write(c.TargetTown); w.Write(c.ReleasedAt); w.Write(c.HasWeatherSpot); w.Write(c.WeatherSpot.X); w.Write(c.WeatherSpot.Y);
            w.Write(c.EmptySince); w.Write((byte)c.Breach);
        }
    }

    /// <summary>The saved commanders whose faction still exists (<paramref name="factionIndex"/> -1: gone). A save of a newer version gives none.</summary>
    public static List<Commander> Read(Stream stream, Func<string, int> factionIndex)
    {
        var list = new List<Commander>();
        using var r = new BinaryReader(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        int version = r.ReadInt32();
        if (version is < 1 or > Version) return list;
        int n = r.ReadInt32();
        for (int i = 0; i < n; i++)
        {
            string fid = r.ReadString(); int id = r.ReadInt32(); string campaign = r.ReadString();
            var c = new Commander { Faction = factionIndex(fid), InstanceId = id, CampaignId = campaign };
            c.Stage = (Stage)r.ReadByte(); c.StageSince = r.ReadDouble(); c.CommandStart = r.ReadDouble(); c.MenStart = r.ReadInt32(); c.Woken = r.ReadBoolean();
            c.DefendersDownSince = r.ReadDouble();
            c.Outward = new Vector2(r.ReadSingle(), r.ReadSingle()); c.Muster = new Vector2(r.ReadSingle(), r.ReadSingle());
            c.HasMuster = r.ReadBoolean(); c.Won = r.ReadBoolean(); c.Reason = (EndReason)r.ReadByte();
            if (version >= 2)
            {
                c.TargetTown = r.ReadInt32(); c.ReleasedAt = r.ReadDouble(); c.HasWeatherSpot = r.ReadBoolean();
                c.WeatherSpot = new Vector2(r.ReadSingle(), r.ReadSingle());
                c.EmptySince = r.ReadDouble(); c.Breach = (Breach)r.ReadByte();
            }
            if (c.Faction >= 0) list.Add(c);
        }
        return list;
    }
}
