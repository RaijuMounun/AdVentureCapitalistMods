# Plan

After each step give Eren a short summary and get approval before the next one.

## Done

- Facts verified on Eren's machine (`docs/game-internals.md`), web research (`docs/research/`).
- Loader decision: BepInEx 5 x86 (`CLAUDE.md`).
- Spec 010 part A done 2026-12-19: AC.Core 0.3.0 shows the game's own big numbers in scientific notation (toggle
  on the State tab). Part B (AC.Auto 0.14.0): use the least valuable owned
  time warp / juicer for an item goal.
- Spec 009 done 2026-12-19: menu overhaul (AC.Core 0.2.0, AC.Auto 0.12.0, AC.Speed 0.4.0): UI scale, resizable
  window, sections, coloured status lines, summary cards, scientific numbers everywhere, income per business.
- Spec 002 v0.2 done 2026-12-18: AC.Speed 0.2.0 (short-cycle businesses sped up, FPS limit steps).
- Spec 002 done 2026-12-18: AC.Speed 0.1.0 (GENERATOR channel speed, FPS unlock, time scale warning).
- Spec 001 done 2026-12-18: AC.Core 0.1.0 (menu, state tab, dump), AC.Logic with tests, CI with Stryker.
- Pre-production docs and spec 001 approved 2026-12-18. Eren starts fresh on the new build; the legacy save is not used.

## Next

1. Spec 003 (draft `docs/specs/003-early-automation.md`): AC.Auto. Approved 2026-12-18; done as AC.Auto 0.1.0; checked on Earth. AC.Auto 0.2.0 adds "Run on events" (checked on the
   "Mükemmel Macera" event).
2. Spec 004 (draft `docs/specs/004-qol-buy-amount.md`): right-click on the buy-amount button steps back (AC.QoL).
   Done as AC.QoL 0.1.0, checked on Earth and on an event.
3. Spec 005 (design draft `docs/specs/005-angels.md`): the angel loop: probe, fast ramp, angel upgrades, timed
   auto reset. Eren's priority, approved 2026-12-18. Phases 1 (probe), 2 (baseline), 3 (fast ramp), 4a (safe angel buy), 4b (angel spend rule) and 5 (auto reset) done. Phase 6 (simulator) only if a real question is left.
4. Goals: done (spec 006, AC.Auto 0.9.0): finished goals are claimed on planets and events. Next, if wanted:
   rank-up (the level-up screen and ladder rewards), and the "collect free tokens" goal.
5. Mini game bots: lemonade stand done (spec 007, AC.Auto 0.11.0), with event tasks and free tokens. Next:
   Business Blocks: spec 008 done as AC.Auto 0.13.0; first live match won 1935 to 375.
6. Optional: look for a fix for the BepInEx exit crash (cosmetic, the save is written first).
