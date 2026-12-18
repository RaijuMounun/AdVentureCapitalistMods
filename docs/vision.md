# Vision and scope

## Vision

Eren restarts AdVenture Capitalist from zero after the October 2026 rewrite. The mods take the boring part off his
hands: the first hours of tapping businesses, waiting, and buying the next thing. He keeps the decisions (when to
reset for angels, what to buy with gold) and sees what the game hides (rates, time to the next purchase).

## In scope

- Reading live game state reliably (cash, businesses, managers, upgrades, angels), shown in an in-game menu and
  dumpable to JSON.
- A speed multiplier for the local simulation.
- Early-game automation: run businesses that have no manager, buy businesses and upgrades by a clear rule, buy
  managers as soon as affordable. Dry run first, like RI.Auto.
- Quality of life: overlays such as time-to-afford and cash per second.

## Out of scope

- Gold, Megabucks, shop purchases, ads, events and event leaderboards (server-side; account risk).
- Editing saves by hand or importing the legacy save into the new build.
- Distribution to other players.

## Roadmap (each item is a spec, then a PR)

| # | Spec | Delivers |
|---|---|---|
| 001 | Core: menu and state reader | Project skeleton, BepInEx setup, F8 menu, live state tab, F9 JSON dump |
| 002 | Speed | Speed multiplier in the menu (after we see how the game measures time) |
| 003 | Early automation | Auto-run, auto-buy managers, auto-buy businesses and upgrades by rule; dry run default |
| 004+ | Angel reset advisor, overlays, Moon and Mars | Decided after 003, based on where Eren is |

Order reason: automation and speed both need state reading, and spec 001 also proves the toolchain (BepInEx on a
32-bit Unity 6 game is not confirmed anywhere). 002 is small and pays off at once; 003 is the main value.
