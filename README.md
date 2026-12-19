# AdVenture Capitalist Mods

[![CI](https://github.com/RaijuMounun/AdVentureCapitalistMods/actions/workflows/ci.yml/badge.svg)](https://github.com/RaijuMounun/AdVentureCapitalistMods/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)

BepInEx 5 plugins for the Steam version of AdVenture Capitalist. The game runs on Unity 6 with Mono, as a 32-bit
build. The plugins add an in-game control menu and a live state readout. They also add a speed multiplier and
automation for the slow parts of the game: running and buying businesses, upgrades, managers, angel resets,
goals and two mini games.

This is a personal, single-player project, published as a portfolio piece. It is not affiliated with or
endorsed by Hyper Hippo. The repository contains no game files, game DLLs or saves.

> [!WARNING]
> The game's Terms of Service forbid modding. The plugins never touch gold, Megabucks, Flex Credits, shop
> purchases or ads, and they never buy mini-game tokens. Even so, use them at your own risk and back up your
> save first (see [Backing up your save](#backing-up-your-save)).

## Contents

- [Features](#features)
- [Requirements](#requirements)
- [Installation](#installation)
- [Usage](#usage)
- [Configuration](#configuration)
- [Building from source](#building-from-source)
- [Project layout](#project-layout)
- [Testing](#testing)
- [Troubleshooting](#troubleshooting)
- [License](#license)

## Features

| Plugin | Version | What it does |
|---|---|---|
| **AC.Core** | 0.3.0 | Hosts the F8 mod menu, which the other plugins add tabs to. Its **State** tab shows live cash, income, angels and income per business. F9 writes a JSON dump of the save. It also shows the game's own big numbers in scientific notation (`1.07e285` instead of named numbers). |
| **AC.Auto** | 0.14.0 | Automation, with a dry run first: <ul><li>runs businesses that have no manager</li><li>buys businesses, upgrades and managers by a spend rule</li><li>buys angel upgrades within a limit</li><li>resets for angels when growth peaks</li><li>claims finished goals</li><li>uses your least valuable owned time warp or profit juicer when a goal asks for one</li><li>plays the Lemonade Stand and Business Blocks mini games</li></ul> |
| **AC.Speed** | 0.4.0 | Speeds up the local simulation with a multiplier. Sets an FPS limit, which matters for businesses with short cycles. |
| **AC.QoL** | 0.1.0 | Right-clicking the buy-amount button steps it back one state (the game's left click only goes forward through x1, x10, x100, Next, Max). |

What the plugins never do:

- Spend gold, Megabucks, Flex Credits or real money.
- Watch ads or pick ad-doubled rewards.
- Open the shop or buy mini-game tokens.
- Start a mini-game match for you.

Angel resets use only the plain claim.

## Requirements

- AdVenture Capitalist on Steam (Windows).
- [BepInEx 5.4.23.x](https://github.com/BepInEx/BepInEx/releases), the **`win_x86`** build (5.4.23.5 or newer for
  the Unity 6 log fix). The game is 32-bit, so the x64 build will not load.
- Only to build from source: the [.NET SDK](https://dotnet.microsoft.com/download) 10 or newer.

## Installation

1. **Install BepInEx.** Extract `BepInEx_win_x86_5.4.23.x.zip` into the game folder, next to
   `adventure-capitalist.exe`. The default Steam path is
   `C:\Program Files (x86)\Steam\steamapps\common\AdVenture Capitalist`.
2. **Start the game once and close it.** BepInEx creates its `BepInEx/plugins` and `BepInEx/config` folders on
   that first launch.
3. **Install the plugins.** Download the latest zip from
   [Releases](https://github.com/RaijuMounun/AdVentureCapitalistMods/releases) and copy its `BepInEx` folder into
   the game folder, merging it with the existing one. The zip also has a step-by-step `INSTALL.txt`. Or build
   them yourself (see [Building from source](#building-from-source)); with `-p:CopyToGame=true` the build
   copies them in. Either way, each plugin ends up in its own folder under `BepInEx/plugins`:

   ```text
   BepInEx/plugins/
     AC.Core/   AC.Core.dll, AC.Logic.dll
     AC.Auto/   AC.Auto.dll
     AC.Speed/  AC.Speed.dll
     AC.QoL/    AC.QoL.dll
   ```

   AC.Core is required: it ships the shared `AC.Logic.dll`, which the other plugins load from there. The other
   plugins depend on it and can be installed in any combination.
4. **Start the game.** `BepInEx/LogOutput.log` should list each plugin as loaded.

To uninstall, delete the `AC.*` folders from `BepInEx/plugins`. To remove BepInEx itself, also delete
`winhttp.dll`, `doorstop_config.ini` and the `BepInEx` folder.

## Usage

### Keys

| Key | Action |
|---|---|
| **F8** | Open or close the mod menu |
| **F9** | Write a JSON dump of the save to `BepInEx/AC.Core` |
| **F10** | Turn the speed multiplier on or off |
| **F11** | Turn automation on or off |

You can change the keys in each plugin's config file.

### The menu

The F8 window has one tab per plugin. Drag the bottom-right corner to resize it, and use the `-` and `+`
buttons in the title bar to scale it. You can collapse sections. The window remembers its size, position and
open sections.

- **State:** live cash, income per second, angels and income per business. The scientific-number toggle is here.
- **Auto:** turn on each automation separately. Status lines say what each one is doing or why it is waiting.
  A list shows the last actions.
- **Speed:** set the multiplier (type it in, or use the steps) and the FPS limit.

### A safe first run

The automations start in **dry run** mode, so they log what they would do and change nothing. A good first
session:

1. Open **Auto**, turn on automation (F11) and the parts you want. Leave dry run on.
2. Check the status lines and the last-actions list, or `BepInEx/LogOutput.log`. The planned actions should
   make sense.
3. Turn off dry run. `DryRun`, `ResetDryRun`, `LemonadeDryRun` and `BlocksDryRun` are separate switches.

### Mini games

The Lemonade Stand and Business Blocks bots play a match after **you** start it. They never start or continue
a match and never spend tokens. Business Blocks plays only against the computer opponent, not online.

### Backing up your save

The save is stored in the Windows registry. Export it before trying a new automation:

```powershell
reg export "HKCU\Software\Hyper Hippo Productions Ltd.\AdCap!" "$HOME\Documents\adcap-backup.reg"
```

To restore it, close the game and double-click the `.reg` file. The game also keeps a cloud copy of the save
(PlayFab) and uploads local changes to it; the `.reg` file restores only the local copy. Always close the game through its own exit or
Alt+F4: killing the process can lose the save.

## Configuration

BepInEx writes one config file per plugin to `BepInEx/config` on the first launch:

| File | Plugin |
|---|---|
| `eren.adcap.core.cfg` | AC.Core: keys, window, `[Numbers] ScientificInGame` |
| `eren.adcap.auto.cfg` | AC.Auto |
| `eren.adcap.speed.cfg` | AC.Speed |
| `eren.adcap.qol.cfg` | AC.QoL |

Almost every setting is also in the menu. The main AC.Auto options:

| Section | Key | Default | Meaning |
|---|---|---|---|
| `Auto` | `Enabled` | `false` | Master switch (F11) |
| `Auto` | `DryRun` | `true` | Log purchases instead of making them |
| `Auto` | `RunBusinesses`, `BuyBusinesses`, `BuyUpgrades`, `BuyManagers` | `false` | The early-game loop |
| `Auto` | `SpendPercent` | `100` | A purchase may cost at most this % of cash |
| `Auto` | `BuySafeAngelUpgrades` | `false` | Once per run, press the game's "buy safe angel upgrades" (up to 1% of angels) |
| `Auto` | `ClaimGoals` | `false` | Claim finished goals |
| `Auto` | `UseItemsForGoals` | `false` | Use the least valuable owned time warp or juicer when a goal asks for one |
| `Auto` | `RunOnEvents` | `false` | Also play event planets (otherwise AC.Auto pauses during an event) |
| `Angels` | `SpendAngelsSmart`, `MaxAngelSpendPercent` | `false`, `50` | Angel upgrades that cost angels, with a cap per run |
| `Reset` | `AutoReset`, `ResetDryRun` | `false`, `true` | Reset for angels when the growth rate has peaked |
| `Minigames` | `PlayLemonade`, `PlayBlocks` | `false` | Mini-game bots, each with its own dry run |

Each key has a description in its config file.

## Building from source

The plugins compile against the game's own assemblies and BepInEx. These are not in the repository, so the
plugins build only on a machine with the game and BepInEx installed.

```powershell
git clone https://github.com/RaijuMounun/AdVentureCapitalistMods.git
cd AdVentureCapitalistMods
dotnet build -c Release
```

The build looks for the game in the default Steam folder. If yours is somewhere else, create
`GamePath.props.user` at the repository root (it is gitignored):

```xml
<Project>
  <PropertyGroup>
    <GamePath>D:\Games\AdVenture Capitalist</GamePath>
  </PropertyGroup>
</Project>
```

To build and copy the plugins straight into `BepInEx/plugins`, close the game first and run:

```powershell
dotnet build -c Release -p:CopyToGame=true
```

Pass a project path (for example `src/AC.Auto`) to build only one plugin.

To publish a release, run `build/release.ps1` from a clean `main`. It builds the plugins, packs them with
`build/INSTALL.txt` into `dist/AdVentureCapitalistMods-v<version>.zip` and creates the GitHub Release. It runs
locally, because the build needs the game:

```powershell
pwsh build/release.ps1 1.0.0
```

## Project layout

```text
src/
  AC.Logic/          Game-independent logic: purchase math, reset rule, mini-game AI, number format.
  AC.Core/           Menu, state reader, scientific numbers, JSON dump.
  AC.Auto/           Automation and mini-game bots.
  AC.Speed/          Speed multiplier and FPS limit.
  AC.QoL/            Small UI fixes.
tests/
  AC.Logic.Tests/    xUnit tests for AC.Logic.
docs/
  vision.md          Goals and scope.
  specs/             One spec per feature, written and approved before the code.
  game-internals.md  Verified facts about the game's code (classes, services, events).
build/Game.props     Game and BepInEx references, shared by the plugin projects.
```

Design rules:

- **Game-independent logic lives in `AC.Logic`.** The decisions (what to buy, when to reset, which mini-game
  move to make) are plain C# with no Unity references, so they are unit tested and mutation tested in CI
  without the game.
- **Game changes go through the game's own services.** The plugins call the game's purchase, consumable and
  goal services and hook it with Harmony prefixes and postfixes, so the game's own checks and save path apply.
  They never write values directly.
- **Every feature starts as a spec** in `docs/specs/`, and every change lands through a small pull request.

## Testing

```powershell
dotnet test tests/AC.Logic.Tests
```

Test strength is measured by mutation testing with [Stryker.NET](https://stryker-mutator.io/), not by
coverage. On every pull request, CI runs the tests and mutates the changed lines of `AC.Logic`. A surviving
mutant fails the build unless it is marked as an equivalent mutant, with a reason. To run it locally:

```powershell
dotnet tool restore
cd tests/AC.Logic.Tests
dotnet stryker
```

CI cannot build the plugins themselves, because they need the game's DLLs. The plugins are checked in the game.

## Troubleshooting

| Problem | Fix |
|---|---|
| No `BepInEx/LogOutput.log` after launch | You installed the x64 build of BepInEx. Use `win_x86`. |
| F8 does nothing | Click inside the game window first so it has keyboard focus, then check the log for errors from `AC.Core`. |
| An automation does nothing | Check its status line on the Auto tab. It may be in dry run, waiting for something, or paused on an event planet. |
| The game crashes when it closes | A known BepInEx issue on this Unity version. The save is written before the crash. |
| Plugins stop working after a game update | The game's internal classes may have changed. Rebuild against the new DLLs and check the log. |

## License

[MIT](LICENSE). AdVenture Capitalist and its assets belong to Hyper Hippo Productions.
