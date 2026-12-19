# 007: Event tasks and the lemonade stand bot

Status: approved by Eren (2026-12-19); done as AC.Auto 0.10.0 and 0.11.0.

Two small automations, one PR each. Both come from the decompiled code (not yet checked at runtime).

## Part A: claim event tasks

Spec 006 claims `GoalService` / `LtdGoalService` goals. On the event, those were 12/12 done, but Eren still earns
points there by doing goals: the event's "Hedefler" screen is a different system.

- `TaskBasedEventService` (one per event planet) holds the event tasks
  (`GetAllActiveTasks()`, `TaskBasedEventModel` with `Progress`, `Goal`, `RewardPoints`, `IsFailed`).
- The task screen's claim button calls the public `TaskBasedEventService.ClaimTask(model)`. It refuses an
  unfinished task, then publishes the model; `TaskMilestoneService` adds `RewardPoints` to the event score unless
  the task `IsFailed`, and the service draws a new task.
- **Design:** the "Claim finished goals" row also claims event tasks: one per decision tick, only when
  `Progress >= Goal` and not `IsFailed` (a failed golden task is left alone; the game's own cleanup removes it).
  The service is captured with a Harmony postfix on `TaskBasedEventService.Init`.
- Pure part in AC.Logic: which task to claim (`TaskClaims.Pick`), red tests first, Stryker 100%.
- PR 21 review: the captured service is tied to the planet active when it was created
  (`TaskClaims.ServiceIsCurrent`), so a stale one from another event is never used; event tasks are claimed even
  when the goal service is missing.
- Checked in game (2026-12-19, AC.Auto 0.10.0, "Mükemmel Macera"): the service is captured for `ftue`; within two
  minutes it claimed `219_CashEarn` (+115), `223_CashHave` (+2000) and `208_CashUpgradeHave` (+115), and the
  event's task screen drew new tasks. "Refresh tasks" is never pressed.
- Not included: the milestone rewards along the score track (`ClaimTaskMilestoneReward`). Eren says those are
  all claimed for this event; a later step if wanted.

## Part B: lemonade stand bot (the fruit-slicing mini game)

### How the game does it

- The swipe is a trigger collider (`LemonadeStandSliceView`). When it touches a fruit,
  `LemonadeStandFruitView.OnTriggerEnter` calls the private `SliceFruit(direction, magnitude, position,
  forceMultiplier, offsetAngle, torque, gravityForce)`. That plays the effect and publishes
  `LemonadeStandFruitSlicedEvent(fruitID)`, or `LemonadeStandBombSlicedEvent` for `fruitID == "bomb"` (bombs
  hurt the order and the score).
- Extra fruit costs nothing: `LemonadeStandGameScreenView.UpdateFruitEntryView` only counts a fruit that is
  still needed for the order and ignores the rest. The only penalty is the bomb (a beet: `NoBeetsSlicedBonus`).
  Eren asked, 2026-12-19.
- Order progress, scoring and rewards all hang off those events, so a direct `SliceFruit` call counts exactly like
  a swipe.

### Design

- New Auto row "Play the lemonade stand (slices fruit, never bombs)", off by default.
- Runs only while a game is on (`LemonadeStandService.IsOrderActive`, service captured on `Init`). Each frame:
  find the live `LemonadeStandFruitView`s and slice every fruit that is not a bomb, not already sliced
  (private `isSliced`), still has its collider on, and is inside the camera view. Slice values: the game's
  defaults from `LemonadeStandSliceView` (force 5, angle 10, torque 2), a random sideways direction.
- Pure part in AC.Logic: the slice rule (`FruitRules.ShouldSlice(id, sliced, colliderOn, onScreen)`), red tests
  first, Stryker 100%.
- **What it never does:** start a game, spend tokens or gold, watch an ad, or use "continue" after a lost order.
  Eren starts a game (token or the daily free play); the bot only plays it.
- **Free tokens:** the row also presses the free token claim (`MinigameListAndActivationService.ClaimFreeToken`)
  when `IsFreeClaimReady` and the tokens are not at the maximum. This is the free button, not the ad one. It also
  completes the Earth goal "collect free tokens".

### Testing without many tokens

- The slice rule is unit tested.
- In game: one round with a free play or token. The log writes every slice and bomb skip, and the round's score.
  A dry run mode logs "would slice X" without slicing, so a round played by hand checks the detection at no extra
  cost.

### Review fixes and in-game check (AC.Auto 0.11.0)

- PR 22 review: `IsFreeClaimReady` reads true until `EndUISetup` applies the saved cooldown, so the claim now also
  waits for the service's `isSetUp`; the reflection on private members is built inside `Tick`, so a renamed
  field turns only the bot off; the slice view is found once per round. The free claim stays live with the
  lemonade dry run on (that one covers slicing); the global dry run stops it.
- The first 0.11.0 build claimed 10 free tokens at launch, possibly before the cooldown was loaded. After the
  fix it no longer claims at launch.
- Round played live (2026-12-19, 10 tokens): 3 stars, every order complete, the "missed beets" bonus (no bomb
  sliced), total 4352, reward 50 chest keys. The Earth goals "collect free tokens" and "play mini games" are done.

## Out of scope

- **Business Blocks** (the second mini game): its code has networking and matchmaking, but Eren says the
  opponents are bots that only claim to be real players (`BusinessBlocksPostFTUEBotMatches` fits that). A spec of
  its own after this one, once the code confirms it.
- Rank-up (Eren: not needed for now).
