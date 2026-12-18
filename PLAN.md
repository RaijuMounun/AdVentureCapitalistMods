# Plan

After each step give Eren a short summary and get approval before the next one.

## Done

- Facts verified on Eren's machine (`docs/game-internals.md`), web research (`docs/research/`).
- Loader decision: BepInEx 5 x86 (`CLAUDE.md`).
- Spec 002 done 2026-12-18: AC.Speed 0.1.0 (GENERATOR channel speed, FPS unlock, time scale warning).
- Spec 001 done 2026-12-18: AC.Core 0.1.0 (menu, state tab, dump), AC.Logic with tests, CI with Stryker.
- Pre-production docs and spec 001 approved 2026-12-18. Eren starts fresh on the new build; the legacy save is not used.

## Next

1. Spec 002 v0.2 (in progress): short-cycle businesses speed up, FPS steps.
2. Spec 003: early automation.
3. Small QoL spec: right-click on the buy-amount button (x1/x10/x100/Max) cycles backwards. Eren's idea, 2026-12-18.
4. Mini game bots: play the game's mini games automatically (which mini games, and how they are scored, to be
   found first). Eren's idea, 2026-12-18. Its own spec.
5. Optional: look for a fix for the BepInEx exit crash (cosmetic, the save is written first).
