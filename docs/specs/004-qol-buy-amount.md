# Spec 004: Right-click the buy-amount button to go back (v0.1)

Status: approved 2026-12-18; done as AC.QoL 0.1.0; criteria 1-6 checked in game
2026-12-18 (see `docs/game-internals.md`, "AC.QoL 0.1.0 runtime check").

`ModMenu.PointerOverMenu` becomes public (read-only) so AC.QoL can use it.

## Goal

The buy-amount button at the top right cycles x1 → x10 → x100 → Next → Max on left click. A left click can only go forward, so reaching the previous state means going around the whole cycle. A **right click** should step back one state. This is Eren's idea (2026-12-18).

This is the first feature of a new plugin, **AC.QoL** (`src/AC.QoL`, depends on AC.Core). Later quality-of-life tweaks go into the same plugin.

## How the game does it (decompiled)

- `TopBarView` holds the button as the private field `buyMultipleView` (a `BuyMultiplierButtonStateView`). A left click calls `BuyMultiplierService.AdvanceSelected()` and plays `sfx_toggle_click`.
- `AdvanceSelected` moves the private `activeIndex` forward over the private list `multiplierStates`. It wraps around at the end of the list and skips states whose entry in `unlockedMultipliers` is false. If no state is unlocked, it falls back to x1 (`multiplierOneStateIndex`). It then sets `ActiveState.Value`.
- Everything else in the game, including the business buttons, follows `ActiveState`.

## Design

1. **Detect the right click.** Read it from IMGUI events in `OnGUI` (`MouseDown`, button 1), the same way AC.Core reads keys, so it works with any Unity input backend. Convert the mouse position to screen coordinates. Check it against the button's `RectTransform` with `RectTransformUtility.RectangleContainsScreenPoint`, using the camera of the button's canvas (null for overlay canvases).
2. **Find the button.** Look up the live `BuyMultiplierButtonStateView` objects only when a right click happens. The game rebuilds the top bar when the planet changes, so the reference is never cached.
3. **Step back.** `BuyCycle.Previous` in AC.Logic mirrors `AdvanceSelected` in the other direction. AC.QoL writes the result into `activeIndex` and sets `ActiveState.Value` to that state. It captures `BuyMultiplierService` with a postfix on `Init`.
4. **Ignore the click when the mod menu is open over the button.** `ModMenu.PointerOverMenu` already tells us this.

The game plays a click sound on left click. AC.QoL does not play it in v0.1; it can be added if Eren misses it.

## AC.Logic (tested, under the mutation gate)

`BuyCycle.Previous(int active, IReadOnlyList<bool> unlocked, int fallback)` returns the nearest unlocked index before `active`, wrapping to the end of the list. If no index is unlocked, it returns `fallback`. It is the exact reverse of the game's loop.

## Acceptance criteria

1. The build is clean, CI is green, and no mutant survives in AC.Logic.
2. A right click on the button steps back one state (for example x100 → x10, x1 → Max), and the business buy buttons update.
3. Locked states are skipped, the same way a left click skips them.
4. Left click behaves exactly as before.
5. A right click anywhere else does nothing new.
6. It still works after switching planet or entering an event.

## Known limits (PR 11 review, accepted)

- The service is the one the game initialised last (one per planet, initialised on planet load). This was right on Earth and on the event.
- No occlusion check: a right click on the button while a popup covers it still steps back. This is harmless.

## Risks

| Risk | Check | Fallback |
|---|---|---|
| The private field names change in a game update | Hooks fail and are logged once; the left click is unaffected | Find the names again |
| The game reads `activeIndex` in a way we have not seen | Criterion 2, then left clicks after a right click (criterion 4) | Call `AdvanceSelected` (n − 1) times instead, which uses only the game's own code |
