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

Added later with Eren's approval: angel resets on a measured rule (spec 005), goal claiming (006), mini-game
bots (007, 008) and opt-in automation on event planets.

## Out of scope

- Gold, Megabucks, Flex Credits, shop purchases, ads and event leaderboards (server-side; account risk).
- Editing saves by hand or importing the legacy save into the new build.
- Support for other players. Prebuilt DLLs are published on GitHub Releases as they are, without support.

## Outcome

Specs 001 to 010 shipped; see `PLAN.md` for what each one delivered. The project ended on 2026-12-20, when the
game was uninstalled.
