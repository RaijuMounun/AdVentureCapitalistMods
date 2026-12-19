# Plan

Status (2026-12-20): **finished.** Every planned spec is shipped. The game is uninstalled, so nothing new can be
checked in game. Prebuilt DLLs are on GitHub Releases.

## Shipped

| Spec | Delivered in | What |
|---|---|---|
| 001 | AC.Core 0.1.0 | F8 menu, live state tab, F9 JSON dump; AC.Logic with tests; CI with Stryker |
| 002 | AC.Speed 0.1.0 to 0.3.0 | Speed multiplier for the generator channel (typed, up to x1,000,000), FPS limit |
| 003 | AC.Auto 0.1.0, 0.2.0 | Run and buy businesses, upgrades and managers; dry run; "Run on events" |
| 004 | AC.QoL 0.1.0 | Right-click on the buy-amount button steps back |
| 005 | AC.Auto (phases 1–5) | Angel loop: probe, fast ramp, safe angel buy, angel spend rule, auto reset. Phase 6 (simulator) dropped: no open question needed it |
| 006 | AC.Auto 0.9.0 | Claim finished goals on planets and events |
| 007 | AC.Auto 0.11.0 | Event tasks, free tokens, Lemonade Stand bot |
| 008 | AC.Auto 0.13.0 | Business Blocks bot (first live match won 1935 to 375) |
| 009 | AC.Core 0.2.0, AC.Auto 0.12.0, AC.Speed 0.4.0 | Menu overhaul: scale, resizable window, sections, scientific numbers, income per business |
| 010 | AC.Core 0.3.0, AC.Auto 0.14.0 | The game's own numbers in scientific notation; use an owned time warp or juicer for item goals |

## Known open points

These are left as they are, since the game is no longer installed.

- Spec 010 part B: no item goal came up before the game was removed, so an actual item use was never seen in game.
- The BepInEx exit crash in `UnityPlayer.dll`, which happens after the save is written. It is cosmetic (see
  `docs/game-internals.md`).
- Two `NullReferenceException`s seen in `BepInEx/LogOutput.log` (the log is not kept), never investigated:
  - one in the AC.Auto probe;
  - one in the AC.Core state refresh, at the angels step at startup.

  Both are caught and logged once.
- An idea that was never specced: the rank-up screen and its ladder rewards.
