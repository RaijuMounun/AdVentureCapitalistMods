# 010: Scientific numbers in the game, and item goals

Status: approved by Eren (2026-12-19). Part A done in AC.Core 0.3.0; part B in AC.Auto 0.14.0.

Two small features Eren asked for together (2026-12-19):

1. The game's own numbers in scientific notation, like the mod menu (spec 009), instead of "609.918 oktogintilyon".
2. When a goal asks to use a time warp or a profit juicer ("Zaman Sıçraması Kullan", "Kâr Sıkacağı Kullan") and
   one is in the inventory, use the least valuable one so the goal completes (the claim itself is spec 006).

## Part A: scientific numbers in the game

### How the game does it (decompiled, not yet checked at runtime)

Every big number on screen goes through `Scaffold.Utilities.NumberFormat`: `Convert`, `ConvertToComponents`
(number and name apart, e.g. the cash counter's big digits and the "oktogintilyon" line), `ConvertNormal` and
`ConvertFractionalExpression` ("12/250 milyon"). Below `largestUnformatted` (1,000,000 by default) they print the
plain number. Above it they build the name from a table of "-illion" words. The code even has a `science` switch
("e" + exponent), but nothing turns it on.

### Design

- AC.Core gets a Harmony prefix on those four methods. Above `largestUnformatted` it returns `SciFormat` text (the
  same as the menu, e.g. "3.60e113"). Below it, the game's own code runs unchanged.
  - `ConvertToComponents` returns `["3.60e113", ""]`, so screens that show the name on its own line show nothing
    there.
  - `ConvertFractionalExpression` returns "1.20e5/3.40e7".
- A toggle on the State tab, "Scientific numbers in the game", on by default. Off restores the game's names.
- AC.Logic: one pure helper (`SciFormat.Components`, `SciFormat.Fraction`) with tests and Stryker; the patch only
  calls it.
- Each patch is wrapped in try/catch; on an error it falls back to the game's code and logs once.

### Risks

- A screen that measures the text width for the name format may look a bit off. Checked by eye in game: cash, a
  business row, the angels screen, goals, the store.
- Text that the game puts together outside `NumberFormat` stays as it is. The in-game check lists any found.

### In-game check (AC.Core 0.3.0)

- Cash counter "1.07e285", business income "9.15e278 /saniye", buy costs "$9.78e280", cash upgrades "$1.00e286",
  angels "8.27e137 Melek". The name line under the cash counter is empty.
- GeneratorService also adds a cost name on its own through `GetPostFixLocalized`; that is patched to "" too.
- Left as named numbers: the career screen's wealth title ("...aire"), built by `GetAireLocalizedKey`.
- The "below the limit" checks are `SciFormat.GameKeeps` (tested); an error turns the patches off until the next
  launch and the State tab says so (PR 29 review).
- Toggle off: the cash counter shows "1,4 KATORNONAGINTILYON" again at once. Texts that redraw only on a change
  (business rows) switch at their next change.

## Part B: use an item for an item goal

### How the game does it (decompiled, not yet checked at runtime)

- Goal types `UseTimeWarp` and `UseProfitJuicer` count with `InventoryItemConsumedConditionHandler`. It listens to
  `ConsumableConsumedEvent`, and the condition's `TargetID` says which items count: one with "any" counts every
  item of that kind, otherwise only the named consumable. `TargetValue` is how many.
- The inventory's "use" button calls `StoreService.CheckForValidConsumption(itemID)`, then
  `ConsumableService.UseConsumableByInventoryID(itemID)`.
  - A time warp is allowed when at least one business is automated.
  - A profit juicer is allowed only when no juicer of another strength is running, and the total stays at most
    24 h.
- Using an item takes it from the inventory with `PurchaseAsync(Cost(itemID, 1))`. That spends that item and
  nothing else, never gold.
- The game publishes the goal event even when the item is missing. So the bot must check that the item is in the
  inventory first: a goal must never be completed for free.

### Design

- New row in AC.Auto's "Goals and events" section, "Use an item for item goals" (off by default). Global dry run
  logs "would use X".
- Each tick (1 s gate), for each active, not completed goal of type `UseTimeWarp` or `UseProfitJuicer` on the
  current planet or event:
  1. Find inventory items that count for the goal. The type comes from the ID (`time.warp` / `profit.juicer.x`),
     the target from `TargetID`. Free and ad time warps (`.free`, `.ad.watch`) and express time warps are never
     used.
  2. Keep only items owned (count ≥ 1) that the game would allow (the `CheckForValidConsumption` rules above).
  3. Pick the least valuable:
     - Time warp: the shortest time (Power in its time unit).
     - Juicer: the lowest strength, then the shortest lifetime.
  4. Use one through `UseConsumableByInventoryID`, the same call as the button.
- One item per tick; a goal that needs more than one gets one per second until it is done.
- `UseFreeTimeWarp` goals are left alone. The free time warp is a cooldown button, not an inventory item; it can
  come later.
- AC.Logic: the choice (which item counts, owned, allowed, least valuable) as a pure function with tests and
  Stryker. AC.Auto gathers the goals, the inventory and the consumable definitions, and calls the game.
- Status: "used 1h time warp for goal X", or "goal X waits: no item", or "goal X waits: another juicer is
  running".

### Risks

- A juicer of another strength may be running for a long time. The goal then waits; the bot does not replace
  the running juicer.
- The time warp and juicer celebration screens open as when Eren presses the button. The bot does not close them;
  they are harmless.

### Implementation notes (AC.Auto 0.14.0)

- `AC.Logic/ItemGoals.cs` (tests, Stryker 100%): family of a consumable, never-used ones, the game's "counts for
  the goal" rule, the least valuable pick.
- `AutoPlayer.UseItemForGoal`, category `ItemGoals`, in the decision gate with its own 1 s gate.
  `ConsumableService` is captured on `Init` (the latest is the active planet's).
- Extra guard found while building it: the goal counts only on its own planet
  (`Condition.CheckCurrentPlanetLocation`), so an item is never used on another planet.
- In game (2026-12-19): the row runs and shows "no item goal" (none was active). **Not yet seen:** an actual use;
  to be checked when a time warp or juicer goal comes up.

## Out of scope

- Using items without a goal, or choosing the best item for profit.
- Buying items, chests or anything with gold.

## In-game check

- Part A: the cash counter, a business row, the angels screen, goals and the store show "e" numbers. Turning the
  toggle off brings the names back.
- Part B: with a time warp goal and a time warp in the inventory, the item count drops by one, the goal completes
  and is claimed. With no item, nothing happens and the status says why.
