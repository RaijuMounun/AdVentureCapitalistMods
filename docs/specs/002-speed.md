# Spec 002: Speed (v0.2)

Status: approved 2026-12-18 (FPS limit reduced to vsync / unlimited until we measure).
Implemented as AC.Speed 0.1.0. Criteria 1-8 checked in game 2026-12-18 (see `docs/game-internals.md`, "AC.Speed runtime check").
v0.2 as AC.Speed 0.2.0: criteria 9 and 10 checked in game 2026-12-18 ("AC.Speed 0.2.0 runtime check").
AC.Speed 0.3.0 added a typed multiplier (up to x1,000,000); 0.4.0 came with spec 009.

## Goal

A speed setting in the F8 menu that makes businesses run faster, without the side effect seen on 2026-12-18:
UnityExplorer's `Time.timeScale = 100` also pushed the game clock (`TimerService.UtcNow`) ahead of real time, the
save got a timestamp in the future, and progress later rolled back (`docs/game-internals.md`).

## How the game measures time (decompiled, see `docs/game-internals.md`, "Time")

- `HotTickObservable` turns `Time.deltaTime` into ticks every frame. `TimerService.StartClock` adds them to
  `RealTicks` (which feeds `UtcNow`, used for save timestamps and offline time) and calls `OnUpdate(delta)`.
- `OnUpdate` sends `delta + pendingDeltaTime[i]` to four timer channels: `STATE`, `GLOBAL`, `GENERATOR`,
  `GOLDEN_TASKS`. Business cycles (`CountdownTimer`, created by `GeneratorService` with `GENERATOR_TIMER`)
  listen only to `GENERATOR`.
- `TimerService.AddTime(GENERATOR_TIMER, span)` is the game's own way to add time to one channel: it goes into
  `pendingDeltaTime` and is sent with the next `OnUpdate`. It does not touch `RealTicks` or `UtcNow`.
- A business pays out **once** when its cycle completes in a frame (`IsComplete` → `GetGeneratorProduction(..., 1.0)`),
  then restarts. Time past the end of the cycle in that frame is lost. So the real speed-up per business is
  capped at about `FPS × cycle length` cycles per real second.
- Managed businesses whose cycle is shorter than 0.1 s switch to a real-time 0.1 s interval and are not affected by
  any timer speed. Not relevant early game (cycles start at 0.5 s and up).
- The Steam build sets `QualitySettings.vSyncCount = 1`, so FPS = monitor refresh rate.

## Design

New plugin **AC.Speed** (`src/AC.Speed`, depends on AC.Core).

1. A Harmony prefix on `TimerService.OnUpdate(long deltaTime)` adds `deltaTime × (multiplier − 1)` ticks to the
   `GENERATOR` channel through `TimerService.AddTime`. Only business cycles speed up.
   - `RealTicks` and `UtcNow` stay real time: save timestamps and offline earnings stay correct.
   - `STATE`, `GLOBAL`, `GOLDEN_TASKS` stay real time: ad cooldowns, event timers and boosts are not touched.
2. **FPS unlock** option, because payouts are capped per frame: sets `vSyncCount = 0` and
   `Application.targetFrameRate = -1` (no limit). Off restores the game's vsync. Eren's monitor runs at 180 Hz, so
   vsync means 180 FPS. First we measure how high unlimited goes; fixed FPS steps are added later from that.
3. **Time scale guard:** if `Time.timeScale` is not 1 (e.g. set in UnityExplorer), the Speed tab shows a red
   warning: "Time scale is X: this also moves the game clock. Set it back to 1."
4. The Speed tab lists each business with its "effective speed":
   `min(multiplier, FPS × cycle seconds)`, which shows where the frame cap bites. (In the Speed tab, not the
   State tab, because AC.Core cannot see AC.Speed's multiplier.)

Rejected alternatives:

| Option | Why not |
|---|---|
| `Time.timeScale` | Moves `RealTicks`/`UtcNow` too; the suspected cause of the rollback |
| Scale `deltaTime` in `HotTickObservable` | Same problem: feeds `RealTicks` |
| Grant cash through `GeneratorService.CalculateEarnings` (time-warp math) every second | Writes currency directly; harder to reason about, bigger account risk. Kept as a later option if the frame cap is too low |

## v0.2 additions (approved by Eren 2026-12-18)

5. **Short cycles.** A managed business whose cycle is under 0.1 s leaves the timer: `GeneratorService` pays it
   `GetGeneratorProduction(model, 0.1 / Duration)` every 0.1 s of real time instead. A Harmony prefix on
   `GetGeneratorProduction` multiplies `cyclesCompleted` by the multiplier for exactly those businesses
   (`Timer.Duration < 0.1`, managed, and more than 1 cycle: the timer path pays exactly 1 and is already sped up),
   so they speed up too. Money still comes from the game's own payout path.
6. **FPS steps.** Unlocked runs at 600-680 FPS on Eren's machine, so the FPS option becomes a row:
   game default (vsync, 180 Hz here), 240, 360, 480, unlimited. Config `FpsLimit` (0 = game default,
   -1 = unlimited) replaces `UnlockFps`.

## Speed tab (F8 menu)

| Control | Kind |
|---|---|
| Speed on/off | Toggle (default **off**) |
| Multiplier: 2, 5, 10, 20, 50, 100 | Button row (default 10) |
| FPS: game default (vsync), 240, 360, 480, unlimited | Button row (default: game default) |
| Measured FPS, current `Time.timeScale` | Labels |

Config `BepInEx/config/eren.adcap.speed.cfg`: `Enabled`, `Multiplier`, `FpsLimit`, `ToggleKey` (default `F10`).

## AC.Logic (tested, under the mutation gate)

- `SpeedMath.ExtraTicks(deltaTicks, multiplier)`: `deltaTicks × (multiplier − 1)`; 0 for multiplier ≤ 1 or a
  negative delta; multiplier clamped to 1000.
- `SpeedMath.EffectiveMultiplier(multiplier, fps, cycleSeconds)`: `min(multiplier, fps × cycleSeconds)`, at least 1.

## Acceptance criteria

1. Build clean; CI green; no surviving mutant in AC.Logic.
2. With speed off, nothing changes (same cycle times as without the mod).
3. At ×10, a business with a manager completes about 10× as many cycles per minute (State tab and a stopwatch,
   e.g. newspaper 3 s → about 0.3 s).
4. Save timestamp check: after 5 minutes at ×10, `TimerStampSaveKey.SaveTime` in a dump is within a few seconds of
   real UTC time (the bug we are avoiding).
5. Close and reopen the game (normal close): progress is kept; offline earnings look normal (not 10×).
6. Setting UnityExplorer's time scale to 2 shows the red warning in the Speed tab.
7. Ad cooldowns and event timers still run at real speed (spot check).
8. With FPS unlocked, the Speed tab shows the measured FPS; the number goes into `docs/game-internals.md`.

v0.2:

9. At x10, the lemon stand (managed, 0.02 s cycle here) earns about 10× per second (State tab cash/s or the
   per-second label above it).
10. Each FPS step limits the measured FPS to about that number; game default returns to vsync.

## Risks

| Risk | Check | Fallback |
|---|---|---|
| Speed capped by FPS for short cycles | Criterion 3, effective column | FPS unlock; later the time-warp grant option |
| Something else listens to `GENERATOR` and misbehaves | Criterion 7 | Narrow the patch to `CountdownTimer.OnTick` of generator timers |
| Faster earnings show on a cash leaderboard (`CashLeaderboardScoreProvider` exists) | Note | Out of scope by Eren's rule; noted as account risk |
| The PlayFab copy of the save shows much faster progress | Note | Same as above; no anti-cheat found so far |

## v0.3: typed multiplier, cap raised to x1,000,000 (Eren, 2026-12-19)

- At the Earth angel wall (3.6e113 angels, pending 1% after 13 minutes), new angels grow with the square root of
  lifetime earnings, so doubling them needs four times the lifetime earnings: about 17 days at x100. Every
  business already runs under 0.1 s per cycle, so speed reaches production through `ShortCyclePatch` with no frame
  cap, and income grows with the multiplier.
- The Speed tab's presets are x10, x100, x1000, x10000 and x100000, and a text box takes any value from 1 to
  1,000,000 ("250", "x250", "1e5", "2,5", "1,000", "1.000"; `SpeedMath.ParseMultiplier`). A comma or dot followed
  by exactly three digits groups thousands, any other single one is the decimal point; "xx5", "Infinity" and
  "1e999" are refused. Return sets the value only while the box has focus. `MaxMultiplier` went from 1000 to
  1,000,000. `ExtraTicks` stays far from overflow (a 1 s frame is 1e7 ticks, times 1e6 is 1e13).

