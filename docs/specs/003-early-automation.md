# Spec 003: Early automation (v0.1)

Status: approved 2026-12-18 with the "cheapest next milestone" rule. Implemented as AC.Auto 0.1.0 (hooks in
`docs/game-internals.md`, "AC.Auto hooks"); criteria 2, 5, 6 checked in game 2026-12-18 ("AC.Auto 0.1.0 runtime check");
3, 4, 7, 8, 9 wait for an angel reset or a missing manager. Adds a master switch (F11, default off).

## Goal

A new plugin, **AC.Auto**, that plays the cash side of a run on its own. It runs businesses that have no manager, buys managers and cash upgrades, and buys businesses by a clear rule. It always goes through the game's own purchase code and never writes currency itself. It starts in dry run: it shows what it would do and buys nothing.

Why now: AC.Speed makes runs fast, so clicking is now the bottleneck. An angel reset wipes managers, upgrades and businesses, so the first minutes of every run are the same clicks.

## The game's purchase paths (decompiled, `tools/out/acs`)

| What | Game code the UI uses | What AC.Auto calls |
|---|---|---|
| Run a business with no manager | `InitGeneratorUIActivity.ProduceAction(model)`, which does `Timer.ResetDuration(); IsRunning = true` | The same method |
| Buy a business | `GeneratorService.GetPredictedCost(...)` for the cost and amount, then `InitGeneratorUIActivity.PurchaseAction(model, amount, cost, ...)`. That method checks cash, calls `Remove(cost)`, then `InventoryItemModel.Add(amount)` | The same two methods, with AC.Auto's own buy state (see rule 4). This does not depend on the game's x1/x10/Max button |
| Buy a manager | `ManagerService.AttemptManagerPurchase(exchangeModel, PurchaseService.EmptyContexts)` | The same method, cash managers only |
| Buy a cash upgrade | `UpgradeService.AttemptUpgradePurchase(upgradeModel, PurchaseService.EmptyContexts)` | The same method, `AllPrimaryCurrencyUpgrades` only |

Step 0 of the implementation finds the exact hooks and records them in `docs/game-internals.md`:

- the `InitGeneratorUIActivity` instance;
- the modifier group and targets for each business, which `BuildGeneratorViewModels` passes to `GetPredictedCost`.

AC.Auto never touches:

- angel upgrades and angel managers, because they spend angels and spending angels lowers income;
- gold and megabucks;
- anything that costs real money;
- event-only currencies;
- angel resets.

## Rules

Each enabled action runs every 0.25 s of real time and makes at most one purchase per tick. This keeps the log readable and lets the game's UI keep up.

1. **Run.** Start every owned business that has no manager and whose cycle is not running.
2. **Managers.** Buy the cheapest cash manager that is affordable.
3. **Upgrades.** Buy the cheapest cash upgrade that is affordable. Cash upgrades are profit multipliers, and in AdCap they are almost always worth buying right away.
4. **Businesses: cheapest next milestone first.**
   - For each business, AC.Auto gets the cost of reaching its next unlock milestone (25, 50, 100, ...). This comes from `GetPredictedCost` with the game's own "Next" buy state.
   - It buys the cheapest of these when it is affordable.
   - A business with no milestone left uses its x1 cost instead.
   - Milestones double speed or multiply profit, so they carry most of the early game.

Safety rules added after review (PR 8): every candidate must be paid in the active planet's cash and have an
amount above 0; a purchase that fails is skipped for 10 s; a category is turned off only after 20 failing ticks
in a row. Rule 4 differs from the game's "Next" button only when no milestone is left (the button buys Max, AC.Auto
buys 1).

Spend guard for rules 2-4: a purchase may cost at most `SpendPercent` of the current cash (default 100%). Lower it to keep a reserve.

Alternatives to rule 4, if Eren prefers one:

| Rule | Pro | Con |
|---|---|---|
| Cheapest next milestone (proposed) | Simple, and follows the game's big multipliers | Ignores how much each business earns |
| Best payback (cost ÷ income gained) | Closer to optimal | Needs a model of milestone rewards (speed x2, profit xN, bonuses for all businesses), and more code to test |
| Cheapest single unit | Simplest | Spreads cash thin and reaches milestones slowly |

## Events (v0.2, Eren 2026-12-18)

AC.Auto works on the open planet with that planet's own cash. On an event planet
(`BalanceSwitchService.IsActiveBalanceAnEvent()`, true for every limited-time event, PvP or not; Earth, Moon
and Mars have no LTE id) it pauses unless **Run on events** is on (default off). On an
event it spends the event's run cash only, the same way as on Earth; event tokens and rewards are never touched.
The setting may be removed once events are known to work.

## Auto tab (F8 menu)

| Control | Default |
|---|---|
| Run on events | Off: paused on event planets (v0.2) |
| Dry run | **On**: it decides and shows what it would do, but buys nothing |
| Run businesses / Buy managers / Buy upgrades / Buy businesses | Each off |
| Spend at most N% of cash | 100 |
| Next planned action per category, with its cost | Label |
| Last 20 actions (time, what, cost), marked "would" in dry run | List |

Config file `eren.adcap.auto.cfg` stores the toggles above, `SpendPercent`, `RunOnEvents` (v0.2), and `ToggleKey`. `ToggleKey` defaults to `F11` and turns all of AC.Auto on and off.

## AC.Logic (tested, under the mutation gate)

- `AutoRules.PickCheapest(candidates, cash, spendPercent)` returns the cheapest affordable candidate within the spend guard, or none.
  - Each candidate has an id and a cost as a `double`. BigDouble is converted at the plugin edge.
  - `double` goes up to 1e308, and Eren is at about 1e16.
- `AutoRules.SpendLimit(cash, percent)` clamps percent to 1..100.
- `ActionLog` is a ring buffer that keeps the last N entries.

## Acceptance criteria

1. The build is clean, CI is green, and no mutant survives in AC.Logic.
2. With dry run on and all actions on, the log fills with "would buy ..." lines and AC.Auto does not change cash.
3. Run: a business without a manager keeps restarting its cycle. Test this after an angel reset, or on a planet where a manager is missing.
4. Managers: a cash manager is bought within a second of becoming affordable.
5. Upgrades: cash upgrades are bought cheapest first, and angel upgrades are never bought.
6. Businesses: milestones are reached cheapest first, and each purchase costs what the game's "Next" button would cost (spot check against the button).
7. With SpendPercent at 50, no purchase costs more than half the cash at that moment.
8. A full run from an angel reset to the first 1e9 cash works with only AC.Auto and AC.Speed and no clicks.
9. After closing and reopening the game, progress and settings are kept.

## Risks

| Risk | Check | Fallback |
|---|---|---|
| `PurchaseAction` and `ProduceAction` are private UI code and may change in a game update | Step 0 records the hooks. If a hook fails, only that action is turned off, and the failure is logged | Find the hooks again after updates |
| A purchase skips something the UI does (sound, notifications, analytics) | Criteria 4-6, in game | Call the view model's purchase action instead |
| Purchases spend cash the player wanted for something else (e.g. an event) | SpendPercent, per-action toggles | Every action is off by default |
| Account risk: automated purchases look like fast play | Note only | Same as AC.Speed; no anti-cheat found |

## Fix: 50 FPS from the cash upgrade scan (AC.Auto 0.11.1, 2026-12-19)

The game sat at about 50 FPS whatever the FPS limit; with AC.Auto off it ran at 629. The cause: "Buy cash
upgrades" filtered `AllPrimaryCurrencyUpgrades` with `OwnedUpgrades.Contains` every frame, and `OwnedUpgrades` is
a list (`ReactiveCollection<string>`), so about a thousand upgrades cost about a million string compares, ~18 ms
a frame. `UnownedCache` (AC.Logic) builds the unowned list once through a `HashSet` and keeps it while the
service and both counts stay the same; the angel upgrade rows use it too. In game: 673-779 FPS with every row on,
and cash upgrades still bought.
PR 23 review: a change that keeps both counts (a subscription upgrade removed while another is bought) would leave
the list stale, so it is also rebuilt once a second. A stale "unowned" entry is harmless (the game refuses to buy
an owned upgrade); a stale "owned" one only delays a purchase by up to a second.

