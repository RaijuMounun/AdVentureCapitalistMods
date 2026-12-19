# 009: Mod menu overhaul

Status: approved by Eren (2026-12-19), with the two additions marked below. Done as AC.Core 0.2.0,
AC.Auto 0.12.0 and AC.Speed 0.4.0.

## Problem (Eren, 2026-12-19)

The F8 window grew one row per feature and is now hard to read:

- The Auto tab is a single flat list of about 15 toggles. Each "next:" status is squeezed into a 200 px column
  beside its toggle, so long texts wrap or get cut off ("Spend angels when the run ends with more (once...").
- The window is a fixed 560 × 480 with Unity's default font. On Eren's screen the text is tiny.
- Nothing groups related rows (cash buying, angels, reset, goals and events, mini games), and the dry run
  sub-toggles look like features of their own.
- The important facts are buried: is it running, what did it do last, when is the next reset, how fast are angels
  growing.

## Design

Same IMGUI host (`ModMenu` in AC.Core, tabs registered by each mod). No new dependencies.

1. **Scale and size.** A "UI scale" setting (0.75 to 2.0, default 1.25, applied with `GUI.matrix`), with -/+
   buttons in the title bar. The window can be resized from its bottom-right corner. Position, size and scale are
   saved (`[Menu]` in AC.Core's config).
2. **Shared styles in AC.Core** (`MenuStyle`), so every tab looks the same:
   - section header: bold text with a thin divider line under it;
   - a status line under each toggle, indented, in a muted colour, wrapping across the whole width;
   - colours: green = doing something now, grey = idle or nothing to do, yellow = waiting (dry run, run start
     being measured), red = error or turned off after failures;
   - collapsible sections (click the header), open or closed state saved.
3. **Auto tab**, top to bottom:
   - **Summary card** (always visible): on/off (F11), dry run, then three lines: last action, next reset (what
     the reset row says now), angels on hand and pending (+x%).
   - **Cash:** run businesses, buy managers, buy upgrades, buy businesses, the spend % slider.
   - **Angels:** safe angel upgrades and managers, smart spend.
   - **Reset:** auto reset, plus "on events too".
   - **Goals and events:** claim goals (and event tasks, same toggle), run on events.
   - **Mini games:** lemonade stand and free tokens.
   - **Advanced** (closed by default): the dry run sub-toggles (reset, lemonade), the probe, R(t).
   - **Last actions** (collapsible): the last 8, newest first.
4. **Speed tab:** a speed row (on/off, presets, the typed box) and an FPS row on top; the per-business table moves
   into a collapsible "Details" section, closed by default.
5. **State tab:** same section style. Added (Eren): each business's income per second and its share of the
   total, from the game's own prediction (`GeneratorService.PredictGeneratorProduction(model, 1)` over the cycle
   length, the figure `GetCashPerSecond` sums), so the biggest earners are visible.
6. **Scientific notation everywhere (Eren).** The mod never uses the game's named numbers ("vigintilyon"): every
   amount in the menu and the log goes through one formatter in AC.Logic (`SciFormat`), built on BigDouble's
   mantissa and exponent so it works past double's range. Under 1000: plain ("512", "12.5"); from 1000: three
   significant digits, "3.60e113".

## Out of scope

- New features or changed behaviour beyond the two additions: only layout, wording and styles change. Every toggle keeps its config key, so
  saved settings stay as they are.
- A new UI framework (uGUI, UI Toolkit). IMGUI is enough for a debug menu and is what every tab already uses.

## Checks

- AC.Logic gets the pure parts with tests (scale clamping, the status-to-colour mapping, the number format, the
  income share), with
  Stryker at 100%.
- In game: screenshots of each tab at scale 1.0 and 1.5, before and after, sent to Eren; every toggle still
  flips its config value; clicks inside the window still don't reach the game (`BlockClicksUnderMenu`, which has
  to follow the scaled and resized rectangle).
