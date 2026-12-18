# 006: Goals auto-claim

Status: approved by Eren (2026-12-19); implemented in AC.Auto 0.9.0.

## Goal

On events (and on planets, where the same system exists), goals ("Hedefler") that are done wait for a click on
"Claim". Each claim gives points toward the next rank and sometimes an item. AC.Auto claims them as soon as they
are done, so points and rewards never wait for Eren.

## How the game does it (decompiled, not yet checked at runtime)

- `BaseGoalService` holds `ActiveGoals` (`GoalModel`, with `Status`: `Active`, `Completed`, `Claimed`).
  There are two instances: `GoalService` (planets) and `LtdGoalService` (events). `InitUIActivity` uses the
  event one when `BalanceSwitchService.IsActiveBalanceAnEvent()`, otherwise the planet one.
- The claim button in the goal popup calls two things:
  1. `BaseGoalService.OnGoalClaimed(goal)` (protected). It does nothing unless `Status == Completed`. It adds the
     points, saves the goal id as claimed, removes it from `ActiveGoals` and draws the next goal.
  2. `InitUIActivity.GrantGoalPopupReward(goal)` (private). If the goal has `RewardInventoryID`, it calls
     `grantRewardService.GrantRewards([RewardData(RewardInventoryID, RewardAmount)])` and plays the reward
     animation.
  A goal with both `RewardInventoryID` and `RewardGachaID` gets an "open chest" button instead
  (`OpenGoalPopupGachaReward`, Capcom events only); a gacha id alone is a plain claim (PR 20 review,
  `GoalDetailsPopupViewModel`). `GoalClaims.IsChest` follows that rule.

## Design

- New category `Goals` in AC.Auto, a row "Claim finished goals", off by default, in the 0.25 s decision gate.
- Each tick: the active goal service (same rule as the game); for each goal with `Status == Completed`, one per
  tick:
  - Call `OnGoalClaimed(goal)` (reflection, so the event service's override that scales the points runs).
  - Then grant the reward the same way the game does: `GrantRewards` with the goal's `RewardInventoryID` and
    `RewardAmount`, without the animation. Only if `Status` went to `Claimed`, so a reward is never granted
    twice.
  - A goal with a gacha reward is left for Eren (it needs the chest screen), with "N goals with a chest wait
    for you" in the status.
- Dry run: logs "would claim X" and changes nothing.
- The services are captured with Harmony postfixes on `Init`, like the others in `GameServices`.
- Pure part in AC.Logic (with tests and Stryker): which goals to claim this tick (`Completed`, not gacha, one at
  a time) and the status text.

## Out of scope (for now)

- **Rank-up** ("Seviye atla"): once points are enough, the game shows a level-up screen and the ladder rewards.
  It is a UI flow with several screens. Next step after this one, with its own short design, if claiming alone
  leaves too much waiting.
- Spending anything. Claiming only adds points and items; nothing here spends gold, Flex Credits or angels.

## Risks

- `OnGoalClaimed` closes the goal popup if it is open (`CloseScreensAsync`). Harmless.
- Without the reward animation the item still lands in the inventory; the in-game check confirms the count
  goes up.
- If the reward grant throws after the claim, the goal is claimed without its reward. It is then `Claimed`, so
  it is never picked again and the reward can never be granted twice; the error is logged with the goal id.
- Like every AC.Auto row, it runs on an event planet only with "Run on events" on.

## In-game check

On the event: finish a goal, turn the row on, see the goal vanish, the points rise, and the reward item count
rise by `RewardAmount`. Then the same on Earth.

Checked in game (2026-12-19, AC.Auto 0.9.0):
- Earth: 45 goals claimed in the first two minutes (`earth_goal_00NN_00`, +1 point each, none with an item), no
  errors. Rank went 3 → 4. Left open: "collect free tokens", "play mini games" and "buy a Profit Juicer chest";
  the last one costs gold, so it stays manual.
- Event ("Mükemmel Macera"): `LtdGoalService` is captured on entering the event, and the row reads "nothing to
  claim (0 in progress)", matching the event's 12/12 goals. A claim on an event is still unseen.
