Raid Commander 1.1.3. Requires the newest Meitou (built and tested on 0.27.0; needs 0.27.0 or newer).


Raids on your base that plan: they wait out the weather, gather, send a herald, size you up, lay siege, and pull back when they are losing.

In the base game a raid on your outpost walks straight in, whatever is in the way: through acid rain that melts it, up to walls it can't get past,
standing under your turrets until a 4-hour timer says it won. Raid Commander gives every hostile raid on your base a commander. Who comes, how many
and how often stay exactly as your game and mods have them; only how the raid fights changes. And when a raid does win, it takes your downed people
captive instead of killing them.

NEW IN 1.1.3
Works on Meitou 0.27.0: there (and on the late 0.26.3 nightlies) the mod switched itself off ("not found: PopulationSystem.Victory"), because the
game's raid victory now reports how the raid ended. A commander's win now tells the game it was won. Wall breach teams also skip walls a raider has found it cannot reach,
as the game's own wall bashers do.

NEW IN 1.1.2
Wall breach teams can find walls again. They search for walls at the base the raid is attacking.

WHAT IT DOES
- Weather sense: a raid that would march through acid rain, gas or burning wind halts outside it and waits until it clears (or turns back after 12 hours).
  Raiders who are immune or wear protection don't count.
- Gathering: the raid stops just outside your base (about 75 m past the edge of a usual base) and waits for its stragglers, those still out of
  sight too, up to an hour (a setting), before it does anything.
- The herald: the leader walks up alone to give the raid's demand while the army waits outside. Answer it, or they attack. A leader who is down
  sends nobody: the army goes on.
- The size-up: a raid clearly outnumbered by your standing people (two to one by default) thinks better of it and turns back.
- Siege: if your base is shut tight, a breach team of up to 5 goes for the gate (or a wall when no gate leads in) while the rest wait outside. Raiders who
  can't reach anyone walk back out instead of standing under your walls. The wall team strikes with each raider's own weapon at the game's own
  pace. Once they break in (gate broken, wall down, or another way found), it is an assault; raiders already inside keep fighting when you shut
  the gate behind them.
- Morale: at 40% of the raid down, dead or carried off it pulls back; at 70% the rest break and run. Its leader going down counts as 15% more.
- One shot wakes the whole raid: attack anyone of a raid while it gathers and all of it turns on you at once.
- No 4-hour timer: a commanded raid ends when it wins, loses, gives up its siege, or runs out of time (24 hours by default). A raid standing in a
  base none of yours is in, with nobody fighting, for an hour is handed back to the game, which ends it by its own rule.
- Sent on: when you leave the base a raid is marching on, the game sends it on to the base you are at; the raid then gathers again outside that one.
- A win is a real win: nobody of yours left standing in the base. Then the raiders carry your downed people off to a cage in one of their towns (or an
  ally's), using the game's own kidnapping.
- Nobody dies in a raid (default): anyone of yours downed in a raid, carried off or caged as a captive stays alive, at death's door if badly hurt,
  until they are free again. Switch this to "They take captives" (people can still die) or "As the base game".
- Messages: the raid says what it is doing (gathering, waiting out the weather and marching on when it lets up, sending the herald, laying siege,
  how it broke in, pulling back, running). The game's own raid messages still come too.
- Customizable: every rule above is on the game's own Settings page (Esc > Settings > Mod settings > Raid Commander) and applies at once.
- Compatibility: the raid data is untouched, so raid mods (bigger raids, new factions, more often) all keep working. Works with Last Stand
  (both keep people alive). Saved with your game; a save made without the mod loads fine.

SETTINGS
Raid Commander on, One shot wakes the whole raid, Weather caution (Ignore / Careful / Very careful), Longest weather wait, Gather before attacking,
Gathering distance, Longest gathering wait, Herald comes forward, Raids size up your base, Turn back when outnumbered, Siege walled bases, Siege lasts up to, Breach team size,
Pull back at losses, Run away at losses, When raiders win, Messages, Longest raid.

LIMITS
- The commander only steers a raid while its leader's squad is near your people (in the loaded world). Far away, raids move as in the base game.
  Weather only hurts people near you anyway, so this covers acid rain.
- Raids the game ends itself (a demand you paid, the cannibals' own retreat, a leader wiped out) are left to the game.
- Captives with no free cage in the raiders' home town are dropped there (the game's rule).
- People of yours who fight a raid away from your base (for example on the road, before it gathers) are not protected from death there. The base
  and the raid's gathering spot are. Downed defenders stay protected until about 3 game hours into the raid's retreat.
- With two rings of walls the breach team goes for the outer gate only.
- The herald's demand needs your camera and one of your people within 250 m of the herald, as in the base game. Otherwise the raid attacks after an hour.

CHECKING IT
F10 > "Raid Commander: raids" shows each raid under command: its stage and how long it has been in it against that stage's limit, the raid's
own time against the longest raid, people standing, morale, the way in and the weather. F10 > "Raid Commander: send a test raid" (type part of a
faction name, or leave it blank for a faction hostile to you) sends a raid at the base nearest the camera, from the faction's nearest town.
The log (versions\<version>\log.txt) says "RaidCommander: ready (1.1.2): ..." with the settings and the parts that are on, and one line per stage
change with the numbers it was decided on.

INSTALL
Copy this RaidCommander folder into Kenshi\mods, add RaidCommander.mod to the end of your mod list (or tick it in the launcher), and allow its code
(launchers without an allow prompt: add "RaidCommander" to "trustedCodeMods" in %LOCALAPPDATA%\Meitou\meitou.user.json).
