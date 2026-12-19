# AdVenture Capitalist Mods: project context

Personal BepInEx mods for AdVenture Capitalist (Steam, Hyper Hippo; Unity 6, Mono, 32-bit). Repo is public on
GitHub (MIT) as a portfolio piece. Prebuilt DLLs are attached to GitHub Releases for players who do not build
(see Release below). Status: finished; the game was uninstalled on 2026-12-20, so nothing is checked in game any more. Owner: Eren. Talk
Turkish, casual tone. Code, configs, commits and docs in English.

## Goal

Help Eren progress again after the October 2026 rewrite reset his progress: read the live game state reliably,
then speed the game up and automate the early-game grind (running businesses, buying businesses, upgrades and
managers), plus quality-of-life tools (overlays). See `docs/vision.md`.

Ethics and leaderboards are out of scope: it is Eren's own single-player use. Risk note below.

## Risk note (account)

- No documented anti-cheat, no ACTk in the build, no reported bans for mods. But the Terms forbid modding and allow
  suspension at Hyper Hippo's discretion.
- Gold, shop purchases, events and event leaderboards are server-side (PlayFab) and shared with mobile players.
  Mods stay away from them: no writing Gold or Megabucks, no purchases, no ads. Automation on event planets is
  opt-in (`[Auto] RunOnEvents`, decided by Eren for AC.Auto 0.2.0).
- Back up the save before every experiment that writes state.

## Verified facts

See `docs/game-internals.md` (build facts, saves, candidate classes). Keep it updated with every finding; mark
anything not verified at runtime.

## Decisions

| Decision | Why |
|---|---|
| BepInEx 5.4.23.x (≥ 5.4.23.5), `win_x86` build | Game is Mono, so BepInEx 5 (stable, the standard for Mono) works without interop. ≥ 5.4.23.5 has the Unity 6 log fix. x86 because the exe is 32-bit. MelonLoader rejected: its Unity 6 work is IL2CPP-side, and Mono needs no interop layer |
| Target `netstandard2.1` | Game ships `netstandard.dll` 2.1.0.0 and Mono `mscorlib` 4.0; plugins reference the real game DLLs |
| One csproj and one DLL per mod; shared code in `AC.Core` | Same shape as the Revolution Idle project. `AC.Core` is itself a plugin (menu, state access); others use `[BepInDependency]` and reference it with `Private=false` |
| Game-independent logic in `AC.Logic` (no Unity or game references) with an xUnit test project | Purchase math and automation decisions are testable in CI and under mutation testing (Stryker.NET), unlike code that needs the game |
| Harmony prefix/postfix, never transpilers unless no other way | Wrap every patch in try/catch and log via the plugin's `Logger` |
| BepInEx `ConfigFile`, one file per plugin (`BepInEx/config/<GUID>.cfg`) | Standard BepInEx config, editable in game by ConfigurationManager later |
| No game DLLs, BepInEx DLLs or saves in the repo; CI builds `AC.Logic` and tests only | Plugin references come from `$(GamePath)`, all `Private=false` |
| Read and change state through the game's own services | e.g. its upgrade and manager services, so the game's own checks and save path apply |
| Close the game through its own exit (or Alt+F4), never kill the process | Hotfix v9.30.2 shows saves on closure are fragile |

## Build

- `GamePath` defaults to the Steam path in `build/Game.props`; override in `GamePath.props.user` (gitignored).
- `dotnet build -c Release -p:CopyToGame=true` copies the plugin DLL to `$(GamePath)\BepInEx\plugins`. Game closed.
- Plugin metadata: `[BepInPlugin("eren.adcap.<mod>", "AC.<Mod>", "<semver>")]`, `[BepInProcess("adventure-capitalist.exe")]`.

## Release

- `pwsh build/release.ps1 <version>` packs `build/INSTALL.txt` and the plugin DLLs into
  `dist/AdVentureCapitalistMods-v<version>.zip` and creates a GitHub Release. It needs the game installed (the
  plugins build against its DLLs), so it runs locally, never in CI. `-SkipBuild` packs the existing
  `bin/Release` output.
- Never put game files, BepInEx or saves in a release zip. Link BepInEx instead.

## Reverse engineering workflow

Mono means the real IL is in `Managed/Assembly-CSharp.dll`: decompile it directly, no Cpp2IL or Ghidra.

1. UnityExplorer (BepInEx 5 Mono build), in game: live objects, fields, method calls. Fastest answer to "where is X".
2. ILSpy (`ilspycmd`, a dotnet tool) decompiles `Assembly-CSharp.dll` to C# in `tools/out/` (gitignored).
   Regenerate after every game update. dnSpyEx if a debugger is needed.
3. Read the developer cheat hooks in the build first (`AddHackTime`, `ChangeOfflineTimeHack`, ...): they show the
   game's own way to change time and currency.

## Process

- Each mod gets a spec in `docs/specs/NNN-name.md` that Eren approves before implementation.
- Branch plus PR per step, squash-merge, never commit to `main`.
- An independent `dev-workflow:pr-reviewer` reviews every PR.
