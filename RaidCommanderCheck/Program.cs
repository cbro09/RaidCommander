using HarmonyLib;
using RaidCommander.Game;

int failed = 0;
void Check(bool ok, string what) { Console.WriteLine($"{(ok ? "PASS" : "FAIL")} {what}"); if (!ok) failed++; }

string mode = args.Length > 0 ? args[0] : "hooks";
if (mode != "hooks") { Console.WriteLine("usage: RaidCommanderCheck hooks"); return 2; }

foreach (var (name, method, required) in Hooks.All)
    Check(method is not null || !required, $"{name} {(method is null ? "MISSING" : "found")}{(required ? " (required)" : "")}");
// The wall blow reads the packet by shape: a changed tuple would quietly give every blow the game's minimum.
Check(Hooks.BlowPacket is null || Hooks.BlowPacket.ReturnType == typeof(ValueTuple<float, float, bool>?),
    $"LockSystem.Packet returns (cut, blunt, animal){(Hooks.BlowPacket is { } bp ? $": {bp.ReturnType}" : "")}");

Check(Hooks.NearestWall?.GetParameters() is [_, _, _, { Name: "town" }, { Name: "ignoreFor" }], "wall targeting passes the raid's target town and the basher to Meitou");
Check(Hooks.VictoryMethod?.GetParameters() is [.., { ParameterType.FullName: "Meitou.Simulation.Population.RaidOutcome" }], "the commander's win passes a raid outcome to Meitou's Victory");
Console.WriteLine($"     {Steering.Forms()}");
// Every method of the mod compiled against this game: a member the DLL calls that the game changed fails here (the PendingTalk call failed only when
// the commander first looked at a raid; a member that went from init to set is invisible to the by-name checks).
{
    int compiled = 0;
    var bad = new List<string>();
    var asm = typeof(Hooks).Assembly;
    Type[] types;
    try { types = asm.GetTypes(); } catch (System.Reflection.ReflectionTypeLoadException e) { types = e.Types.Where(t => t is not null).ToArray()!; bad.Add($"types: {e.LoaderExceptions.FirstOrDefault()?.Message}"); }
    const System.Reflection.BindingFlags all = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance
        | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.DeclaredOnly;
    foreach (var t in types.Where(t => !t.ContainsGenericParameters))
        foreach (var m in t.GetMethods(all).Cast<System.Reflection.MethodBase>().Concat(t.GetConstructors(all)))
        {
            if (m.IsAbstract || m.ContainsGenericParameters || m.GetMethodBody() is null) continue;
            try { System.Runtime.CompilerServices.RuntimeHelpers.PrepareMethod(m.MethodHandle); compiled++; }
            catch (Exception e) { bad.Add($"{t.Name}.{m.Name}: {e.GetType().Name}: {e.Message.Split('\n')[0]}"); }
        }
    Check(bad.Count == 0, $"every method of {asm.GetName().Name} compiles against this game ({compiled} methods){(bad.Count > 0 ? ": " + string.Join("; ", bad.Take(5)) : "")}");
}

var harmony = new Harmony("RaidCommanderCheck");
try
{
    var on = RaidCommander.Patches.PatchSet.InstallAll(harmony, line => Console.WriteLine("     " + line));
    Check(true, $"every patch applied: {string.Join(", ", on)}");
    foreach (var m in harmony.GetPatchedMethods())
        Console.WriteLine($"     patched {m.DeclaringType?.Name}.{m.Name}");
}
catch (Exception e) { Check(false, $"patches: {e.GetType().Name}: {e.Message}"); }
finally { harmony.UnpatchAll("RaidCommanderCheck"); }
Check(!harmony.GetPatchedMethods().Any(), "every patch removed");

// The settings page as the game reads it (ModContext.AddSettings builds this group; its constructor throws on a setting it can't show).
try
{
    var group = (Meitou.Modding.ModSettingsGroup)Activator.CreateInstance(typeof(Meitou.Modding.ModSettingsGroup),
        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic, null, ["RaidCommander", "RaidCommander", new RaidCommander.SettingsPage()], null)!;
    bool defaults = group.Settings.All(x => x.IsDefault);
    Check(group.Settings.Count == 18 && defaults, $"settings page valid: {group.Settings.Count} settings ({string.Join(", ", group.Settings.Select(x => $"{x.Key}={x.Text}"))})");
    foreach (var x in group.Settings.Where(x => x.Kind == Meitou.Modding.ModSettingKind.List))
        Check(x.Choice >= 0, $"list '{x.Label}' shows its default '{x.Text}' as one of {x.Options.Count} choices");
}
catch (Exception e) { Check(false, $"settings page: {(e.InnerException ?? e).GetType().Name}: {(e.InnerException ?? e).Message}"); }

Console.WriteLine(failed == 0 ? "ALL PASS" : $"{failed} FAILED");
return failed == 0 ? 0 : 1;
