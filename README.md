# PeglinEnemyIntents

Know what's coming. Every enemy shows its next move above its head during your turn, the way Slay the Spire does it, drawn with Peglin's own orbs: a sword and a number for an attack, a doctorb for a heal, the real status icon for a debuff. Peglin shows the total damage heading its way, and how much your Ballwark will soak up.

## Features

- **One icon per enemy.** Above each enemy's head, gently bobbing, an orb from the game shows what it does next. The number beside it is the damage, Strength and Cruciball included.
- **Bigger hits look scarier.** Melee attacks step up from sworb to double-edged sworb, worbhammer and eviscorbate as the damage grows (10, 20 and 30), and big numbers turn orange.
- **Every kind of move.** Melee (sworb), shots (signal boostorb, with `3×2` for several shots), charging up (lightning orb, with the damage and `in 3` turns), walking forward (best foot forwarb, faded), buffing allies (swoltorb), healing allies (doctorb), debuffing Peglin (the status's own icon and amount), summoning (necorbmancer), special boss actions (summonorb), stunned or skipping a turn (ohmygorb). Anything it can't predict shows mirrorb.
- **Extras.** A move that does two things shows both, like a hit followed by a buff for every enemy, or a walk followed by a shot.
- **Hover for details.** Mouse over an intent and the game's own tooltip gives the enemy's name and a plain sentence: *Shoots twice for 3 damage each (6 total).* Blinded enemies show their chance to miss, and attacks that ignore Ballwark or take max HP say so.

  ![Hovering a boss's intent shows its name and what it will do](https://raw.githubusercontent.com/PierreMaraisZA/PeglinEnemyIntents/main/media/hover-intent.png)

- **Incoming damage.** A parchment badge over Peglin adds up every hit landing this turn, with Ballwark's share beside it. Hover it for how much HP that costs you.

  ![The incoming damage badge over Peglin, with its tooltip](https://raw.githubusercontent.com/PierreMaraisZA/PeglinEnemyIntents/main/media/incoming-damage.png)

- **Always up to date.** Predictions follow the board live. Kill or stun the front enemy mid-shot and the archers behind it change from shooting to walking forward.
- **Exactly the game's rules.** The mod replays the game's own turn logic on a copy of the board, in the game's order, so enemies that walk into a gap another enemy left, or hit harder after an ally's buff, are predicted right. Enemies that move in their own way are followed too: fliers that land and take off, enemies that run back or flee, teleporters and rolling squares. It never changes an enemy, a counter or a roll.
- **Matches the game.** The icons are the game's orbs and status icons, the numbers use the health bars' font, and the intents hide while enemies take their turn or a menu is open, and come back for yours.

## For mod authors

Other mods can supply intents for their own enemies, read what's shown, or hide everything, through `IntentsApi`, found by its simple type name. Add `[BepInDependency("PeglinEnemyIntents", BepInDependency.DependencyFlags.SoftDependency)]` so your plugin loads after this one.

```csharp
using System;
using System.Linq;
using BepInEx.Bootstrap;
using Battle.Enemies;

static void RegisterIntents(string myGuid, Func<Enemy, string> intentFor)
{
    if (!Chainloader.PluginInfos.TryGetValue("PeglinEnemyIntents", out var info) || info.Instance == null) return;
    Type api = info.Instance.GetType().Assembly.GetTypes().FirstOrDefault(t => t.Name == "IntentsApi");
    var version = api?.GetProperty("ApiVersion")?.GetValue(null) as int?;
    if (version == null || version < 1) return;
    api.GetMethod("SetIntentProvider")?.Invoke(null, new object[] { myGuid, intentFor });
}
```

| Member | What it does |
|---|---|
| `int ApiVersion { get; }` | 1 |
| `void SetIntentProvider(string guid, Func<Enemy, string> provider)` | Your intent for an enemy as a text spec, or `null` for no opinion. The first registered provider with an answer wins. |
| `void SetVisibilityFilter(string guid, Func<bool> show)` | Return `false` to hide all intents and the incoming badge. |
| `string GetIntent(Enemy enemy)` | The intent on screen for an enemy, as a spec, or `null`. |
| `bool IntentsShown { get; }` | True while intents are on screen. |
| `void RemoveAll(string guid)` | Removes your registrations. |

A spec is one or more parts joined by ` + `, the first being the main icon: `melee 12`, `ranged 3x2` (up to 999 hits), `charging 18 3` (damage, then turns until it lands; add `ranged` for a shot), `charging 2` (no damage), `move 1`, `buff 2`, `heal 30`, `debuff Blind:2 Poison`, `summon`, `special`, `stunned`, `unknown`, `none`. Text after `|` in a part replaces its tooltip line (not for `melee` and `ranged`, whose line always gives the damage), as in `special|Rings the bell.` A label can't contain ` + `, which always starts the next part. `GetIntent` returns labels the same way. An invalid spec is ignored, and the first one from each provider is logged.

## Installation

**With a mod manager (recommended):**
1. Install r2modman or the Thunderstore Mod Manager.
2. Search for PeglinEnemyIntents and install it. BepInEx is installed for you.
3. Launch Peglin.

**Manually:**
1. Install [BepInExPack_Peglin](https://thunderstore.io/c/peglin/p/BepInEx/BepInExPack_Peglin/).
2. Put `PeglinEnemyIntents.dll` in `Peglin/BepInEx/plugins/`.
3. Start the game once to create the config file.

## Settings

Turn the intents on and off in game with **Show Enemy Intents** in the Options menu (above Delete Save Data), or with F10. Everything else is in `BepInEx/config/PeglinEnemyIntents.cfg`, or a mod manager's config editor.

| Setting | Default | What it does |
|---|---|---|
| `Enabled` | true | Show enemy intents during your turn |
| `ToggleKey` | F10 | Turn the intents on and off in game |
| `ShowMoveIntents` | true | Show the faded icon over enemies that will only walk forward |
| `ShowIncoming` | true | Show the incoming damage badge over Peglin |
| `Bob` | true | Let the icons bob gently |
| `Scale` | 1 | Size of the icons and the badge (0.5 to 2) |
| `OffsetX` | 0 | Move the intents left (negative) or right (positive), in pixels at 1920×1080 (-500 to 500) |
| `OffsetY` | 0 | Move the intents down (negative) or up (positive), in pixels at 1920×1080 (-500 to 500) |
| `EnableLogging` | true | Write informational messages to `BepInEx/LogOutput.log` |
| `LogPredictions` | false | Write each enemy's predicted move to the log as their turn starts, then what they actually did |

## Compatibility

- Built for **Peglin v2.0.20**. On other versions the mod writes a warning to the log, as some features may not work.
- Requires [BepInExPack_Peglin](https://thunderstore.io/c/peglin/p/BepInEx/BepInExPack_Peglin/).

## Good to know

- **Predictions are for the coming enemy turn.** Enemies that arrive in a new wave after it, and anything decided by chance (a Blind miss, a Ballusion dodge), can't be known in advance. The tooltip says when an attack may miss.
- **They show what happens if your shot changed nothing.** Kills, stuns and broken shields from the shot you're aiming change the enemies' turn; the icons update as soon as they do.
- **The incoming total counts every hit landing.** Relics and statuses that change damage as it lands (halving, dodging, preventing the first hit, Intangiball) aren't counted.
- **Some bosses do their own thing.** The mines dragon's charge and fire breath, the stomper, the Spirit of Radia's phases and the demon wall are each predicted with their own rules. The demon wall's bite kills outright, and its intent and the badge say so. A boss the mod can't read shows mirrorb instead of a guess.
- **Statuses a shot carries aren't shown.** A projectile or fire breath that also puts a status on you shows only its damage.
- **Your save is untouched.** The mod only reads the battle and writes nothing but its config.

## Some of my other mods

- [PeglinBalatroScore](https://thunderstore.io/c/peglin/p/PierreMarais/PeglinBalatroScore/) — a Balatro-style pegs × damage score, with flames and a bomb chest.
- [PeglinEggAutoDiscard](https://thunderstore.io/c/peglin/p/PierreMarais/PeglinEggAutoDiscard/) — spend a discard on the Egg automatically, so you never shoot it by accident.
- [PeglinFonts](https://thunderstore.io/c/peglin/p/PierreMarais/PeglinFonts/) — change the font of every text in the game.
- [PeglinKeybinds](https://thunderstore.io/c/peglin/p/PierreMarais/PeglinKeybinds/) — rebind keyboard and controller controls from inside the game.
- [PeglinMaxSpeed](https://thunderstore.io/c/peglin/p/PierreMarais/PeglinMaxSpeed/) — play at up to 15× speed without physics bugs.
- [PeglinOrbOrder](https://thunderstore.io/c/peglin/p/PierreMarais/PeglinOrbOrder/) — draw support orbs earlier in your sack more often.
- [PeglinQuickRestart](https://thunderstore.io/c/peglin/p/PierreMarais/PeglinQuickRestart/) — hold a button to restart your run.
- [PeglinRelicRerolls](https://thunderstore.io/c/peglin/p/PierreMarais/PeglinRelicRerolls/) — reroll the relics you're offered.

[Check out all my Peglin mods](https://old.thunderstore.io/c/peglin/p/PierreMarais/)

### [Please consider buying me a coffee ☕](https://ko-fi.com/pierremarais)
