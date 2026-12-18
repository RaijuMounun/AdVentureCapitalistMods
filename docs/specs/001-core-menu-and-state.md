# Spec 001: Core, menu and state reader (v0.1)

Status: approved 2026-12-18. Implemented (AC.Core 0.1.0). Criteria 1, 2, 3, 4, 5, 7 pass. 6 (click-through) failed
with the EventSystem approach, fixed with a raycast block, waiting for Eren's re-test. 8: progress kept, but every
exit crashes; caused by BepInEx itself, the save is written first (see `docs/game-internals.md`). Open questions from step 0.4 answered in `docs/game-internals.md`, "Runtime findings".

## Goal

An in-game window (F8) that shows the live state of the current planet, and a key (F9) that dumps the full state
as JSON. It also delivers the project skeleton and proves the toolchain on this game.

Why first:
- Automation (spec 003) and speed (spec 002) both need reliable state reading and a place for their controls.
- BepInEx on a 32-bit Unity 6 Mono game is not confirmed anywhere. A small read-only mod proves it before we
  build anything that writes.
- Merging RI.Core and RI.StateDump into one first step is fine here: Mono gives full IMGUI and no interop, so both
  are small.

## Non-goals (v0.1)

- No writing to game state. Strictly read-only.
- No speed, no automation (specs 002 and 003).
- No Gold, events or shop data in the menu (the dump may contain them as the game serializes them).

## Step 0: environment (done by Claude, with Eren's OK for each download)

1. Install BepInEx 5.4.23.x `win_x86` into the game folder. Launch once, check `BepInEx/LogOutput.log` for the
   Unity version line and no errors. Close the game through its own exit.
2. Install UnityExplorer (BepInEx 5 Mono build) for live inspection.
3. Install `ilspycmd` as a global dotnet tool; decompile `Assembly-CSharp.dll` into `tools/out/` (gitignored).
4. Discovery, written to `docs/game-internals.md`: where the new save lives (no local `.sav` after the first
   launch; PlayFab, PlayerPrefs or on exit); where the current planet, cash, businesses (owned count, cycle
   progress, manager) live; how the save is serialized; whether legacy `Input` is enabled (the new Input System
   is); how the game measures time (for spec 002).
5. Back up the save location found in step 4 to a folder outside the repo. If the save is server-side only,
   record that instead; nothing local to back up. The old Steam Cloud saves are not used and not touched.

If BepInEx fails to load, stop and report; fallback is the next BepInEx 5 release or MelonLoader 0.7.3 (Mono).

## Behavior

1. `AC.Core` loads with the game and logs `AC.Core 0.1.0 loaded`.
2. **Menu (F8)**: an IMGUI window, draggable by its title bar, position remembered. Tabs registered by plugins:
   `ModMenu.Register(string tab, Action draw)`. A tab that throws shows the error in red, is logged once, and the
   other tabs keep working. While the pointer is over the window, clicks do not reach the game UI below.
3. **State tab** (the first tab, in `AC.Core`):
   - Planet name, cash, cash per second (if the game exposes it), angels (current and claimable on reset).
   - One row per business: name, owned count, manager yes/no, cycle progress, and time until the next one is
     affordable at the current rate.
   - Refreshes at most 4 times a second.
4. **Dump (F9)**: serialize the game's own save model with the game's own `Newtonsoft.Json` settings (same path as
   the save system), wrap it with a `meta` block, write
   `<GamePath>/BepInEx/AC.Core/dump-<yyyyMMdd-HHmmss-fff>.json`, log the path and size. The game's base64 zlib
   payloads are decoded recursively so the dump is plain JSON.
5. Before the save is loaded, the State tab shows "waiting for save" and F9 logs a warning and does nothing.
6. Every exception is caught and logged with the failing step. The game keeps running.

Dump format:

```json
{
  "meta": { "modVersion": "0.1.0", "gameVersion": "<Application.version>", "dumpedAtUtc": "<ISO 8601>" },
  "save": { ... }
}
```

## Config (`BepInEx/config/eren.adcap.core.cfg`)

| Key | Default | Meaning |
|---|---|---|
| `MenuKey` | `F8` | key name |
| `DumpKey` | `F9` | key name |
| `WindowX`, `WindowY` | `40`, `40` | remembered window position |
| `OutputDir` | empty | empty means `BepInEx/AC.Core` |

## Privacy

The dump contains only the game save model. It never reads PlayFab session tokens, Steam auth or login data. If
the save model holds account ids or tokens, those fields are dropped before writing. Dumps stay in the game
folder, outside the repo.

## Project skeleton (delivered with this spec)

```
AdVentureCapitalistMods/
  Directory.Build.props     GamePath, netstandard2.1, BepInEx and game references (Private=false), CopyToGame
  GamePath.props.user       optional override, gitignored
  AdVentureCapitalistMods.sln
  src/AC.Core/              plugin: menu, state tab, dump
  src/AC.Logic/             no Unity or game references: time-to-afford math (on `double`)
  tests/AC.Logic.Tests/     xUnit
  .github/workflows/ci.yml  build and test AC.Logic; Stryker.NET on changed lines
```

## Acceptance criteria

1. `dotnet build` succeeds with no warnings from our code; CI is green and no mutant survives in `AC.Logic`.
2. The game starts with BepInEx and the mod; the log shows `AC.Core 0.1.0 loaded` and no errors from it.
3. F8 opens and closes the menu; dragging works; the position survives a restart.
4. The State tab values match what Eren sees on screen (cash, owned counts, managers) on Earth.
5. F9 writes a JSON file that parses and contains `meta` and `save`.
6. Clicking inside the menu does not buy or tap anything in the game below.
7. Ten F9 presses in a row cause no visible hitch and create ten files.
8. Closing the game through its own exit keeps progress (checked after one restart).

## Risks and fallback

| Risk | Check | Fallback |
|---|---|---|
| BepInEx 5 does not load on 32-bit Unity 6 | Step 0.1 | Newer BepInEx 5 build, then MelonLoader 0.7.3 Mono |
| Legacy `Input` is disabled (new Input System only) | Step 0.4 | Read keys through `UnityEngine.InputSystem.Keyboard.current` |
| Cash is a custom big-number type (`BigMath.Runtime.dll` ships) | Step 0.4 | `AC.Core` formats numbers with the game's own formatter for display; `AC.Logic` works on a `double` view (time-to-afford math only) |
| Save model holds tokens | Discovery | Field drop list, see Privacy |
| IMGUI clicks fall through to the uGUI game screen | Criterion 6 | Disable the `EventSystem` while the pointer is over the window (RI.Core approach) |
