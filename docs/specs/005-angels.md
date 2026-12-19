# Spec 005: Angel loop: measure, ramp fast, spend angels, reset on time (design, v0.1)

Status: approved 2026-12-18 (probe first, then Eren's manual first reset as the baseline). Phases 1 to 5 are done in AC.Auto; phase 6 (simulator) was dropped. Each phase below gets its own small spec section and PR. This
document fixes the plan, the measurements and the decision rules.

## Goal

AC.Auto plays a whole run on its own: it climbs fast after a reset, buys the angel upgrades that pay for
themselves, and resets at the moment that grows the angel count fastest over time. Every rule is chosen from
measurements, not from folklore. This is Eren's request (2026-12-18). Mini game bots wait until this is done.

## What the game does (decompiled, 9.30.2)

All of these are in `tools/out/acs`.

| Fact | Where |
|---|---|
| Lifetime angels `L(c) = floor(sqrt(9 c / 1e11) / 2) * rate − spent`, where `c` is lifetime cash. Earth `rate` = 1. | `BasePrestigeService.CalculateAngelInvestors` |
| Angels on reset `= L(total + thisRun) − L(total)`. Spent angels cancel out, so spending never lowers what a reset pays. | `InternalCalculateAngelInvestors` |
| Profit multiplier from angels: `1 + angels × b`, with `b` = 0.02 plus angel-effectiveness modifiers. | `PrestigeService.UpdatePrestigeProductionModifier` |
| A reset clears businesses, managers, **all upgrades (cash and angel)**, unlocks and cash. Angels on hand stay. | `RegisterResettable` list, `UpgradeService.Reset` → `OwnedUpgrades.Clear()` |
| So an angel upgrade lasts **one run**, but the angels paid for it are gone **for good**. | same |
| "Buy safe angel upgrades" buys angel upgrades in list order while their summed cost is at most 1% of angels on hand. | `QuickBuyUpgradeService.GetQuickPurchaseableUpgradeDefinitions` |
| "Buy all cash upgrades" (same service) buys every affordable cash upgrade in one call. | `PurchaseAllAvailableUpgradesOfCurrency` |
| The reset flow offers an ad (or a paid boost token) for bonus angels. The plain "claim" button calls the private `InitUIActivity.PrestigeAndReset(amount, adBoosted: false)`. | `InitUIActivity.OfferPrestigeAdWatch` |
| The game raises "angels doubled" when the pending angels reach the angels already earned. | `BasePrestigeService.BaseInit` |

The angel formula was checked against the live game: the State tab shows +8,013 on reset for about 2.9e18
lifetime cash, which is what the formula gives with `rate` = 1.

## Where Eren is now (2026-12-18, measured)

- Earth only. The Moon opens at rank 6 and Mars is locked too.
- **0 angels, +8,013 on reset.** No reset has happened on this save. The first reset alone multiplies profit by
  about 161 (1 + 8,013 × 0.02).
- Income is 4.99e13/s at the managed rate (AC.Speed ×100 on top). Every business has a manager. Lemon is at
  500/600; the others are at 200-250.
- AC.Auto 0.2 buys at most **one** item per category every 0.25 s (spec 003). Right after a reset almost
  everything is affordable at once, so this cap is the likely cause of the slow ramp Eren sees.

## Community knowledge (web research, 2026-12-18; sources were thin and often old)

- The common reset rule is "reset when the pending angels double what you have" (`P ≥ A`). The game's own
  notification uses the same rule. Nobody derives it, and one old thread says the exact timing "doesn't matter
  much".
- The wiki's angel-upgrade thresholds: buy all-profit upgrades costing up to 20% of angels for ×2, 30% for ×3,
  40% for ×4, 50% for ×5-9, and 60% for ×10 or more. It is not known whether the wiki assumes upgrades survive a
  reset; in 9.30 they don't, so these numbers are a starting point to test, not a rule.
- "Angel effectiveness" upgrades (+percentage points on `b`) are worth more the more angels you have.
- No calculator or optimizer was found that models time.

## The three decisions and how we decide them

### 1. Ramp after a reset (throughput)

**Rule:** in each tick, keep buying until nothing in a category is affordable, with a cap of N purchases per
frame so a frame never stalls. Cash upgrades go through the game's own "buy all" call. The tick runs every frame
while something is affordable, and every 0.25 s otherwise.

**Measure:** the time from reset until income is back at the pre-reset level, with AC.Auto 0.2 (baseline) and
with the new rule. Also "idle cash": how long affordable purchases waited.

### 2. Angel upgrades (what to spend)

Phase 3a starts with Eren's idea: press the game's own "buy safe angel upgrades" once after every reset, and
again whenever the angel count changes. It is cheap and uses the game's own code. Because the safe button keeps
spending under 1%, it can hardly hurt.

Phase 3b checks whether to spend more. The question for one upgrade, with A angels on hand, cost c and profit
multiplier g: does buying it end the run with **more angels on hand**?

- Without it: `A + P`.
- With it: `A − c + P'`, where P' is the pending angels with the run's earnings scaled by
  `g × (1 + (A−c)b) / (1 + Ab)`.
- Pending angels grow with the square root of run earnings while the run dominates lifetime cash, so earnings
  ×k give about √k as many pending angels.
- Example: a ×3 upgrade costing 30% of angels, in a run that doubles the angels (P = A). Earnings scale by
  3 × 0.7 = 2.1, so P' ≈ 1.45 P, and the run ends with 0.7A + 1.45A = 2.15A instead of 2A. It is worth buying.

This rule goes in AC.Logic with tests. It needs the real angel-upgrade table (cost, target, effect, intensity),
which the probe dumps (phase 1). Effectiveness upgrades change `b` instead of profit, and the same rule covers
them with `g = (1 + A_after × b') / (1 + A_after × b)`.

### 3. When to reset (timing)

Let `M = 1 + Ab` be the multiplier now, `M' = 1 + (A + P(t))b` after a reset, and t the time since the last
reset, ramp included. What compounds is the multiplier, so the target is to maximise the **growth rate of
ln M over time**:

`R(t) = ln(M'(t) / M) / t`, and reset when R(t) has passed its peak.

- R rises while the run is still cheap to extend, peaks, then falls as P(t) grows like √earnings. The peak is
  the reset point.
- A faster ramp (decision 1) shortens the "dead" part of t, so the peak and reset come earlier. The rule adapts
  by itself.
- The doubling rule `P ≥ A` is one fixed point on this curve. The probe logs R(t) during real runs, and we
  compare where the doubling rule and the peak fall, and how many angels per hour each gives.

**Guards:**
- At least G pending angels, and at least one minute of run.
- A peak only counts once R has dropped for a sustained window (e.g. 30 s), so noise does not trigger a reset.
- Never during an event, a popup or an ad flow.
- Reset only through the game's plain claim path (`adBoosted: false`). No ads and no boost tokens.
- Dry run first: the Auto tab shows "would reset now (+P angels, R peaked X s ago)" before AC.Auto may reset.

## Phases (one PR each, in this order)

| # | What | Output |
|---|---|---|
| 1 | **Probe** (read-only): once a second it writes a CSV row: real time, run time, cash, income/s, lifetime cash, angels, pending, R(t), and the purchase count. It also dumps the angel-upgrade table and the business definitions once per planet load. | `BepInEx/AC.Auto/probe-*.csv` and `angel-upgrades-*.json`. Measurement only. |
| 2 | **Baseline run.** Eren does the first reset by hand with the game's button (+8,013 angels) while the probe runs, and AC.Auto 0.2 plays the ramp. | Measured ramp time, R(t) curve, idle cash |
| 3 | **Fast ramp** (AC.Auto 0.3): the drain loop from decision 1. | The ramp re-measured and compared with phase 2 |
| 4 | **Angel upgrades**: (a) the game's safe button after each reset; (b) the end-of-run rule from decision 2, if the dumped table shows it beats (a) | AC.Logic rule plus tests, toggles |
| 5 | **Auto reset**: the R(t) peak rule with guards, dry run first, then live | Toggle, off by default |
| 6 | Optional **simulator** in AC.Logic, calibrated with the probe data, to compare policies in seconds instead of hours | Only if phases 2-5 leave a real question |

Each phase passes the usual gates: tests first for AC.Logic, Stryker at 100%, review, an in-game check, and a
save backup before anything that writes game state.

## Phase 1: probe (AC.Auto 0.3.0)

- `Probe` in AC.Auto, toggle `[Probe] Enabled` (default on), read-only. Once a second it appends a row to
  `BepInEx/AC.Auto/probe-<time>.csv`. The columns are `ProbeRow.Header` in AC.Logic, a pinned file format.
- Run time starts at a reset seen while the game runs (that planet's `timesPrestiged` changes; each planet
  keeps its own clock, and a planet switch is not a reset), so R(t) is empty until the first reset after launch.
- `earnPerSecond` is the change in this run's earnings over the second, so purchases do not distort it. It is
  empty on the first row after a planet switch or a reset. Values past 1e308 are written as empty cells.
- Once per planet load it writes `tables-<planet>-<time>.json`: every angel and cash upgrade (id, cost, target,
  effect, intensity, owned) and every business definition.
- The Auto tab shows the probe status and R(t) in ln per hour.
- Done when: the CSV and the tables file appear in the game folder, R(t) appears after a reset, and the run
  clock restarts on the next reset.

### First probe output (2026-12-18, build before the PR 13 review fixes)

- Earth: 9,950 angels pending, 0 on hand. The bonus per angel is **0.045-0.055, not 0.02**: Earth cash upgrades
  raise angel effectiveness too (they reset with the run).
- 194 Earth angel upgrades: 109 raise output (all businesses or one), 4 raise angel effectiveness (+0.02 each),
  and 81 have no modifier (rewards). The first one is ×3 for all businesses at 10,000 angels.
- The event's internal planet id is `ftue`. Eren had 12 resets and 1.29e9 angels there. The old build read the
  switch to it as a reset, which the review fix covers.

## Phase 2: baseline run (2026-12-18, measured)

The first Earth reset was done by Claude with the game's own button: "al", then "Sıfırla ve Al", then "Geç" on the
Flex Credit offer. The other option, "keep progress" for 20 gold, was not taken. The run used AC.Auto 0.3.0
(spec 003 rules, all categories live) and AC.Speed ×100. Data: `probe-20261218-215750.csv`.

| Measure | Value |
|---|---|
| Before reset | 3.6e15/s earned; 0 angels, 11,676 claimed; bonus per angel 0.055 |
| Back to pre-reset income | **12 s** after the reset |
| Ramp done (cost wall: the cheapest next milestone is far away) | about 25 s; then 2.3e18/s, ~640× the pre-reset rate |
| AC.Auto actions in the first 15 s | 85 (about 6/s at its 4 ticks a second with several categories) |
| R(t) peak | **94 ln/h at run second 33**, with P = 16,026 = 1.37 × A |
| At 5 min | P = 117k (10 × A), R down to 29 ln/h |

**What this means:**
- The ramp is short, but in a run that should last about 35 s, 12-25 s of ramp is a large share. Phase 3
  (fast ramp) pays off.
- The best reset point comes very early, near "pending ≈ angels on hand". The "33 s" belongs to this run
  only: every run grows faster than the last, so the rule never uses a fixed time. It computes R(t) live and
  resets at its peak, wherever that falls. It agrees with the community's
  doubling rule at this stage, but the R(t) rule finds it without a fixed ratio.
- Waiting 5 minutes instead of 33 s gave 10× the angels in one reset. Resetting at every peak compounds much
  faster: ln-growth of 94/h versus 29/h. Auto reset (phase 5) is the biggest lever.
- Popups after a reset: the Flex Credit offer, then a store offer ("Bizden Birisin Teklifi"). AC.Auto kept
  buying behind both.

## Phase 3: fast ramp (AC.Auto 0.4.0)

Eren (2026-12-18): the baseline's 12 s is itself slowed down by the 0.25 s tick, and buying by hand is faster.

- **Live, every frame:** each category calls its buy step again and again until nothing is affordable, through
  `FrameBudget` in AC.Logic. The budget is at most 50 purchases or 3 ms per frame, shared by all categories.
  Order: Run, Managers, Upgrades, Businesses; at most 20 per category per frame, so the later ones always get a
  share. Live, business starts are not logged (they repeat every cycle).
- Known limit: the game's "buy all" also buys upgrades that are on the 10 s failure cooldown.
- **Dry run** keeps one decision per category every 0.25 s.
- **Separate pending slots:** each async category (managers, upgrades) waits only for its own last purchase.
  A purchase whose task is already done (the usual case for cash) lets the frame go on.
- **Cash upgrades:** when the game's "buy all" is unlocked and SpendPercent is 100, AC.Auto calls
  `QuickBuyUpgradeService.PurchaseAllAvailableUpgradesOfCurrency` once. Otherwise it buys them one at a time.
- **Errors:** a category that throws is held for 0.25 s. 20 errors in a row (about 5 s) turn it off until
  restart, as before.
- **Done when:** a reset measured with the probe gets back to pre-reset income clearly faster than the 12 s
  baseline, and the frame rate stays smooth.
- **Checked 2026-12-18:** Eren reset the event (`ftue`) by hand 5 times with 0.4.0, in `probe-20261218-222705.csv`.
  - In the first second after each reset, AC.Auto made about 95 purchases (the action count jumps by about 95).
    With 0.3.0 that took about 15 s.
  - Eren reports it plays smoothly ("çok iyi oldu").
  - The R(t) peak in those runs fell around run second 24-28. Each reset multiplied the angels 5-21×.
  - An Earth reset to compare with the 12 s baseline is still to do. It comes with phase 4a.

## Phase 4a: the game's safe angel buy (AC.Auto 0.5.0)

Eren (2026-12-18): after every reset, press "buy safe angel upgrades". This calls the button's function, not
the button.

- New category **Buy safe angel upgrades** (`BuySafeAngelUpgrades`, default off).
- Once per run (planet + reset count, `OncePerRun`), it calls
  `QuickBuyUpgradeService.PurchaseAllAvailableUpgradesOfCurrency(angel currency)`. That is the button's own
  code: unowned angel upgrades in list order, up to 1% of angels on hand.
- The game's "buy all" is unlocked on events after the first reset, but on planets only by the **quickbuy
  manager** (`manager.generator.earth.quickbuy`, `ManagerService.CheckQuickBuyManagerPurchased`). When it is
  unlocked, AC.Auto calls the button's function. Otherwise it takes the same list once per run and buys it one
  at a time through `UpgradeService.AttemptUpgradePurchase`. It stops at any item above 1% of the angels at that
  moment, so the game never shows its "spend angels?" confirmation. (Found in game 2026-12-18: on Earth the
  first design waited forever.)
- The row previews the press with `SafeAngel.Plan` (AC.Logic, the game's rule, tested): "N for X angels".
- It only counts upgrades paid in the current planet's angels, so a stale service after a planet switch buys
  nothing.
- Dry run logs "press safe angel buy: …" and buys nothing.
- Done when: after a reset, the log shows the safe buy once, the angel count drops by at most 1%, and it does
  not repeat in the same run.

Checked in game (2026-12-18, Earth, 2.145 million angels after a reset (1% = 21,450)): the first build waited for the
game's buy-all, which never comes on Earth without the quickbuy manager. With the fallback, after a restart the
log shows `safe angel buy: 1 for 10.000,00 angels, one at a time`, then `buy 0057 for 10.000,00 angels`, and the
row reads "done for this run". 0057 (x3 all businesses, 10k) is the only list-order prefix within 1%: the next item, 0058, costs 100k. The
table dump right after shows 0057 owned.

Known limits (PR 15 review): the fallback checks each item against 1% of the angels at that moment, which
falls after every buy, so it can stop a little earlier than the game's button (it never buys more). Turning on
dry run mid-queue pauses it (`SafeAngelQueue`, tested).

## Phase 4b: spend angels when the run ends with more (AC.Auto 0.6.0, approved 2026-12-18)

### What the table holds (Earth, dumped 2026-12-18 with the reward fields)

| Kind | Count | Example | Verdict |
|---|---|---|---|
| Output ×N for **all** businesses | 19 | 0060 ×5 at 1e9, 0061 ×9 at 1e11, 0074 ×11 at 1e12 | candidates |
| Angel effectiveness +Δb | 4 | 0058 +0.02 at 1e5, 0059 +0.02 at 1e8, 0137 +0.1 at 1e33 | candidates |
| Output ×N for **one** business | 90 | 0087 news ×3 at 2.5e14 | later: needs each business's income share; the cheapest is far away |
| Reward: free businesses | 81 | 0062 +10 news at 2.5e7 | never: +10 units on top of hundreds is worth almost nothing |

### The rule (AC.Logic `AngelSpend`, tested)

Buy an upgrade only if the run then ends with **more angels on hand**. With A angels on hand, cost c, lifetime
cash before the run T, the expected pending angels at the reset P, bonus per angel b and Δb, and output ×g:

- Lifetime angels `L(x) = rate × sqrt(9x / 1e11) / 2` (no floor, for the estimate).
- The run's expected earnings: `E = L⁻¹(L(T) + P) − T`.
- The upgrade scales them by `k = g × (1 + (A − c)(b + Δb)) / (1 + A b)`.
- Ends with `A − c + L(T + kE) − L(T)` instead of `A + P`. Buy if that is larger.
- Greedy: buy the best gain, recompute with the new A, b and k, and repeat until no gain is positive.

Inputs and guesses:

- P is a forecast: `ExpectedRunGain × A`, default 1.0 (the run doubles the angels). The phase 2 baseline
  peaked at P = 1.37 A, so 1.0 is on the careful side. Phase 5 can replace it with the measured R(t) peak.
- b is the current bonus per angel. It rises during a run (cash upgrades raise it), so effectiveness upgrades
  are, if anything, undervalued early in a run.
- Buying a ×5 for all businesses pays up to about half of the angels on hand when P = A (break-even near 52%). So 4b will spend
  much more than the 1% safe button. That is the point, and the risk.

### How it buys

- Once per run, after the safe buy, live only (dry run logs "would buy X: +N angels at run end").
- It calls what the game's own quick buy does: `prestigeCurrencyModel.Remove(cost)` then
  `UpgradeService.OnPurchaseSuccess(model)`. That skips the "spend angels?" popup, which
  `AttemptUpgradePurchase` shows above 1%.
- Toggle `SpendAngelsSmart`, default off. Guard: never spend more than `MaxAngelSpendPercent` (default 50%)
  of the angels on hand in one run.
- Done when: dry run on Earth logs the plan with the numbers; live, the angels drop by the plan's cost and the
  output multiplier rises; nothing repeats in the same run.

Implementation notes:

- Inputs come from the game: A from the angel inventory, T = `GetCashSoFar() − earned this run`, b =
  `CurrentPerPrestigePointBonus`, rate = the private `accumulationRate`. If any of them is not a finite double
  (very late planets pass 1e308), the row says so and buys nothing.
- It waits while the safe angel buy still has items queued or in flight, so the two never buy the same item.
- Candidates are the unowned angel upgrades with target `generators` and effect `output` (×intensity, the
  game's `FromPercentCompounding`) or `baseAngelEffectiveness` (+intensity to b, added in
  `PrestigeService.UpdatePrestigeProductionModifier`). Rewards and single-business upgrades are left out.
- It decides only near the start of a run: while the pending angels are at most 10% of the expected
  (`AngelSpend.EarlyEnough`), because the model assumes the whole run is still ahead. Turned on mid-run, it
  waits for the next run (PR 16 review).
- When the safe buy is on, it waits until the safe buy has decided for this run (PR 16 review).
- It buys in the game's order: `OnPurchaseSuccess`, then take the angels, so an error in the grant costs
  nothing (PR 16 review).

Checked in game (2026-12-18, Earth reset from 2.135M to 399.08M angels, b = 0.045):

- Dry run: `would spend angels: 2 for 110.000 angels, +695,476 million at run end: 0057, 0058`. The same
  inputs from the probe CSV give +6.955e8 by hand. 0059 (+0.02 for 1e8, a quarter of the angels) does not pay.
- Live, with the safe buy off so this path did the buying: `done for this run: bought 2 of 2`, angels
  399.08M → 398.97M (−110k), and the ramp ran on as before (+344M pending after about 40 s).
- Known limit: in dry run with the safe buy on, this row waits for the safe buy, which only decides live. Turn
  the safe buy off to preview this plan.

## Phase 5: auto reset at the R(t) peak (AC.Auto 0.7.0)

Eren (2026-12-18): it may reset unattended once its dry run looks right.

- `ResetTimer` (AC.Logic, tested): tracks the highest R(t) of the run. A reset is due when R has stayed at
  least `DropPercent` (2%) under that peak, the peak was at least `WindowSeconds` (5 s) ago, the run is at
  least `MinRunSeconds` (10 s) old, and the pending angels are at least `MinPendingRatio` (0.5) × the angels on
  hand (and more than 0). The window and run time are real seconds, so AC.Speed changes nothing.
- The run start is known only when AC.Auto watched the reset itself: the planet's count went up by one while
  that run was active and the row ran without a gap of more than 2 s. After a launch, a planet switch, or a gap,
  the start is unknown and R(t) means nothing, so the doubling rule decides: reset once pending ≥ angels on
  hand, after the minimum time (PR 17 review: a launch mid-run used to read a falling R and reset blindly).
- The reset is the prestige service's own `PrestigeAndReset(pending, adBoosted: false)`, the call behind
  "Sıfırla ve Al", guarded and wrapped by `PrestigeInProgress` like the game's UI. No rewarded ads, no boost
  tokens, no gold, and none of the reset popups open. The service also asks for an interstitial ad
  (`adplacement.interstitial.angelclaim`), exactly as it does when you press the button yourself.
- If the reset throws, auto reset turns off until restart and is never retried (PR 17 review).
- The three once-per-run decisions (safe angel buy, smart angel spend, auto reset) run four times a second,
  each called once, outside the 3 ms purchase budget. Found in game with 0.7.0: run every frame inside the
  budget, their scans used up the 3 ms, and the categories after them (smart spend, businesses, reset) never
  ran.
- Toggles: `AutoReset` (off), `ResetDryRun` (on: purchases stay live, the row logs "would reset now: +P
  angels, R peaked X s ago" once per run), `AutoResetOnEvents` (off: events stay manual, as this section
  originally said).
- The row shows the run time, R now, and the peak with its second.
- Done when: in reset dry run, "would reset" appears near the R peak on Earth; live, AC.Auto resets there, the
  angels rise by the pending amount, and the next run starts on its own (safe buy, smart spend, ramp).

Checked in game (2026-12-19, Earth, AC.Speed as Eren had it):

- After a launch, the run start was unknown: `would reset now: +45,058 billion angels, pending >= angels (run
  start unknown)` 10 s in. Live, it reset; the next run's start was known.
- Peak rule in reset dry run: R rose to a peak of 123.9 ln/h at run second 36, the row logged `would reset now:
  +212,755 billion angels, R peaked 6s ago` at second 42, and R fell to 89.6 by second 77.
- Live, unattended: 10 resets in about 2 minutes, runs of 10-17 s (the 10 s minimum often binds), each
  followed on its own by the safe buy, the smart spend and the ramp. Angels on hand went from 3.99e8 to
  2.05e16; the bonus per angel reached 0.125 as smart spend bought the effectiveness upgrades.
- The minimum run time now decides many resets. Whether a lower minimum pays is a later tuning question
  (phase 6 or a config change), not a bug.

## Fixes after phase 5 (2026-12-19, found by Eren in game)

- **Businesses stopped buying late in a run.** The scans of the categories before them (run, managers, cash
  upgrades) used up the 3 ms frame budget, so "buy businesses", last in the frame, was never called; turning
  cash upgrades off freed the time. `FrameBudget.Frame.Drain` now gives every category its first call whatever
  the time (the purchase cap still holds); the time cap only limits repeats.
- **Auto reset stuck after a big reset.** The game froze for over 2 s, and the 2 s gap check marked the next run's
  start as unknown, so the doubling rule waited for pending ≥ angels. The gap is now 30 s, and turning the row
  off, pausing on an event, or turning AC.Auto off clears the run directly.
- **Auto reset on events**: Eren wants it there too. The toggle is now in the menu ("Auto reset on events too").

## Faster safe buy, and angel managers (AC.Auto 0.8.0, Eren 2026-12-19)

- With 1e31 angels, 1% covers dozens of angel upgrades. The fallback bought them one at a time through the
  async `AttemptUpgradePurchase`, four times a second, so a run of 10-15 s ended before it was done. It now buys
  the whole list in one call through `GameHooks.BuyWithAngels` (the game's quick-buy path), each item still
  checked against 1% of the angels at that moment (`SafeAngelQueue`).
- **Angel managers** (`manager.generator.<planet>.<business>.angel.discount`, paid in angels): the same rule,
  once per run, cheapest first, the prefix within 1% of the angels (`SafeAngel.Plan`), through
  `ManagerService.AttemptManagerPurchase`. Each is checked against 1% of the live angels first, so the game's
  "spend angels?" popup never opens.
- Upgrades and managers each have their own 1% (so up to about 2% of the angels per run), and each single
  purchase stays under the game's confirmation threshold (PR 19 review). A manager whose purchase does not
  complete at once is tracked, and the rest of that run's managers wait for the next run.
- **Smart spend decides mid-run too.** Runs got so fast that pending passed 10% of the expected within the first
  quarter second, so "decide only while pending ≤ 10%" never let it decide. `AngelSpend.Run` now takes the cash
  already earned this run: an upgrade multiplies only the rest of the run (`L(T + E₀ + k·E_rest)`), so the plan is
  right at any point, and the 10% guard is gone.
- The safe buy, the angel managers and the smart spend each write a summary line to `LogOutput.log`.
- Checked in game (2026-12-19, Earth, around 1e78 angels): every run buys 108-114 angel upgrades and 12 angel
  managers at once right after the reset, then smart spend decides ("nothing pays this run": everything worth it
  was already inside the safe 1%). Auto reset keeps going every 17-26 s.

## Risks

| Risk | Handling |
|---|---|
| A reset is irreversible | Eren does the first one by hand. Auto reset is off by default and starts in dry run. The registry is backed up before every test session. |
| A wrong angel spend loses angels for good | 4a only spends under 1%. 4b is checked against the dump and tested before it spends anything. |
| Popups (celebration, ad offer, offline earnings) after a reset block the UI | The probe logs them; auto reset waits until no popup is open |
| Offline time: nothing runs while the game is closed | Out of scope. The game keeps its own offline earnings. |
| Events have their own angels | Earth (and later Moon/Mars) first. Events stay manual until the planet loop works. |

## Questions for Eren

1. Order: probe first, then the first reset by hand with the probe running (recommended, because it gives the
   baseline ramp)? Or reset right now and skip the baseline?
2. Ad-boosted angels: never (recommended: the plain claim only).
3. Once auto reset is trusted, may it reset while you are away from the PC?

## Fix: auto reset stalled after every launch (Eren, 2026-12-19)

Eren saw angels stop growing. After a launch or a planet switch AC.Auto had not seen the run start, so the reset
fell back to "pending >= angels". At the Earth wall (3.6e113 angels, pending 1% after 13 minutes) that takes days,
and every restart (there were many that day) started the wait again. Now AC.Auto watches the game's
"earned this run" for 10 s, takes the income from it, and back-dates the run start by earned / income
(`RunEstimate.SecondsBefore`). R(t) then decides as usual; the reset row shows "(estimated)". Income grows during a
run, so with smooth income the estimate is a lower bound and the reset waits a little longer than the true peak.

PR 26 review: a lump in "earned this run" (offline earnings, a bonus) or a speed lowered since the run began makes
the estimate too long, and R(t) can then pass its "peak" at once. Accepted: a reset still needs pending of at
least `MinPendingRatio` × angels (0.5 by default) and the minimum run time, so a too-early reset still adds at
least half the angels on hand; it never loses angels, it only lands before the best moment.

