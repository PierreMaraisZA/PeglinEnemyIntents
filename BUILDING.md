# Building PeglinEnemyIntents

## Requirements

- Windows with **Peglin** installed (the build references the game's own DLLs, which can't be shared in this repo).
- **BepInEx 5** installed in the game folder ([BepInExPack_Peglin](https://thunderstore.io/c/peglin/p/BepInEx/BepInExPack_Peglin/)).
- **.NET 8 SDK** (`winget install Microsoft.DotNet.SDK.8`).

The project expects the game at the default Steam location,
`C:\Program Files (x86)\Steam\steamapps\common\Peglin`. If yours is elsewhere, add `-p:GamePath="D:\Games\Peglin"`
to the build commands (or `-GamePath` to `pack.ps1`).

## Build

```
dotnet build PeglinEnemyIntents.csproj -c Release
```

The build copies the DLL into the game's `BepInEx\plugins\PeglinEnemyIntents\` folder. Restart Peglin after building.

## Tests

```
dotnet test tests/PeglinEnemyIntents.Tests.csproj
```

The turn prediction, icon choice, numbers, tooltip text, incoming damage, API specs and visibility rules live in
`src/Core` with no Unity references, so they can be tested without the game.

## Package

```
powershell -ExecutionPolicy Bypass -File pack.ps1
```

Checks the versions agree, runs the tests, builds Release and writes `dist\PierreMarais-PeglinEnemyIntents-<version>.zip`.

## Icon

`icon.png` is an in-game screenshot (`media/icon-source.png`), cropped square and scaled to 256×256.

## Project layout

| Path | What's there |
|---|---|
| `src/Core/TurnSimulator.cs` | Replays the game's enemy turn on a copy of the board to predict each enemy's move |
| `src/Core/IntentModel.cs` | The board, enemy and intent types the simulator works on |
| `src/Core/IntentText.cs` | Icon choice, the numbers beside icons and the tooltip sentences |
| `src/Core/IncomingDamage.cs` | The total damage and Ballwark share for the badge over Peglin |
| `src/Core/IntentSpec.cs` | The text form of intents used by `IntentsApi` |
| `src/Core/IntentVisibility.cs` | When intents are on screen |
| `src/Core/GuidRegistry.cs` | Other mods' callbacks, by GUID |
| `src/Plugin.cs` | Entry point and all config settings |
| `src/GameReader.cs` | Copies the live battle into the simulator's board (reads only) |
| `src/OrbIcons.cs` | Finds the game's orb sprites used as icons |
| `src/IntentHud.cs` | The canvas, refresh loop, placement over enemies, hover and the badge |
| `src/IntentView.cs` | One enemy's icon, number and extras |
| `src/IntentTooltip.cs` | The parchment tooltip |
| `src/IncomingBadge.cs` | The incoming damage badge |
| `src/IntentsApi.cs` | The API for other mods |
| `src/PredictionLog.cs` | Optional log of predictions and what happened |
| `src/Patches.cs` | Patch on EnemyManager.TakeTurns that logs predictions as the enemies start acting |
| `src/OptionsMenuPatch.cs` | The Show Enemy Intents row in the Options menu |
| `src/GameTooltip.cs` | Shows the intents' text in the game's own tooltip |
| `src/OutlinedLabel.cs` | Outlined text for the numbers beside icons |
| `src/UiKit.cs` | Shared colours, fonts and text helpers |
| `src/Reflect.cs` | Safe reads of the game's private fields |
| `src/ModLog.cs` | Logging that respects the EnableLogging setting |
| `media/` | Screenshots for the README, and the icon's source |
| `tests/` | xUnit tests for `src/Core` |
