# Game internals

Notes from reverse engineering AdVenture Capitalist (Steam app 346900). Facts only. Every entry says how it was
verified; anything not checked at runtime is marked **unverified**.

## Build facts (Steam build 27225517, checked 2026-12-18)

| Item | Value | How verified |
|---|---|---|
| Install path | `C:\Program Files (x86)\Steam\steamapps\common\AdVenture Capitalist` | `appmanifest_346900.acf`; `libraryfolders.vdf` lists only one Steam library |
| Executable | `adventure-capitalist.exe`, data folder `adventure-capitalist_Data` | directory listing |
| Unity | 6000.0.58f2 (Unity 6) | version string in the `globalgamemanagers` header and in `UnityPlayer.dll` |
| Scripting backend | **Mono** (`MonoBleedingEdge/EmbedRuntime/mono-2.0-bdwgc.dll`) | `Managed/Assembly-CSharp.dll` exists (3.0 MB), no `GameAssembly.dll`, no `global-metadata.dat` |
| Architecture | **32-bit x86** | PE machine field `0x014c` in the exe, `UnityCrashHandler32.exe`, native plugins in `Plugins/x86` |
| `app.info` | company `Hyper Hippo Productions Ltd.`, product `AdCap!` | file contents |
| Mod loader | none installed (no `winhttp.dll`, `doorstop_config.ini`, `BepInEx/`, `MelonLoader/`) | directory listing |
| Obfuscation | none seen: type and member names are readable in `Assembly-CSharp.dll` | identifier strings |
| Anti-cheat | no ACTk (no `CodeStage`/`Obscured*`), no EAC/BattlEye | string search over all `Managed/*.dll` |
| IMGUI | `UnityEngine.IMGUIModule.dll` present; Mono builds are not stripped like IL2CPP | file present; **unverified** that it renders |
| Input | new Input System is active; whether legacy `Input` is also enabled is **unverified** | `Player.log`: "Input System module state changed to: Initialized"; both `Unity.InputSystem.dll` and `UnityEngine.InputLegacyModule.dll` ship |
| Big numbers | `BigDouble` from `BigMath.Runtime.dll` (game DLL); cash per second and costs use it | decompiled `GeneratorService` signatures |

## Backend and services (from shipped assemblies)

Shipped and likely online: PlayFab (`PlayFab.dll`, `HyperDrive.PlayFab.Runtime`), Photon (`PhotonClient`, `Photon.Chat`),
SignalR, Firebase (Analytics, Crashlytics, Remote Config, Messaging), Steamworks.NET (`ca.hyperhippo.steamworks`),
Braze, AppsFlyer, ad SDKs (MaxSdk, TapJoy, MyChips), Unity Purchasing. Hyper Hippo's own framework is "HyperDrive"
(~60 `HyperDrive.*.dll`).

## Saves

| Item | Value | How verified |
|---|---|---|
| Steam Cloud files | `Steam/userdata/<id>/346900/remote/`: `earth-gamestate-3.sav`, `earth-playerdata.sav`, event saves `YYMM_<theme>-gamestate-3.sav` | listing; newest dated 2025-06-23, `root 0` (Steam Remote Storage API) in `remotecache.vdf` |
| Local data folder | `%USERPROFILE%\AppData\LocalLow\Hyper Hippo Productions Ltd_\AdCap!\`: `Player.log`, splash screen cache, `com.unity.addressables\`; **no save file** | listing after the first launch on 2026-12-18 |
| Account | the game logs in to PlayFab at startup (`PlatformAccount: Successfully logged in`) | `Player.log` |
| Where the new save lives | **PlayerPrefs** (registry `HKCU\Software\Hyper Hippo Productions Ltd.\AdCap!`), keys `save.balance.earth`, `save.shared.data`, each with `.hash` and `.hash.pending`; plus a **PlayFab UserData copy** under the same keys | key names read from the registry after a clean exit (2026-12-18); code in `Scaffold/GameSaveManager.cs`, `AdCapScaffold/GameSaveContainer.cs` |
| Save code | `GameSaveManager`, `GameSaveModel`, `GameSaveContainerModel`, `JsonSaveService`, `AdCapSnapshotUtility`, `HyperDrive.VersionedSaves.Runtime` | type names in `Assembly-CSharp.dll`; behaviour **unverified** |

The old Steam Cloud saves predate the update that reset progress. Do not touch them by hand.

How saving works (decompiled, not traced at runtime):

- `GameSaveManager.SaveGame(sourceId, forceRemote)` asks every registered `GameSaveContainer` for its data.
  `GameSaveContainer.GetSaveData` serializes a `GameSaveContainerModel(timestamp, key, saveVersion, data)` with
  `JsonConvert` and writes it to PlayerPrefs `save.<key>` at once (local save).
- The same data goes to PlayFab `UpdateUserData`, rate-limited by `SaveConfig.SavingTimerSeconds` unless forced.
- `LoadGame(key)` always calls PlayFab `GetUserData` first. Only if that succeeds: the local PlayerPrefs copy
  wins when it exists and deserializes (`TryGetLocalSerializedSaveData` does no hash check), otherwise the remote
  data is used. After 5 failed PlayFab calls it publishes `GameSaveFailedEvent` and loads nothing: **no offline
  load**. The `.hash` / `.hash.pending` keys are used by `TryResolveRemoteSaveData` (not read yet).
- Payload: PlayerPrefs `save.<key>` holds JSON `GameSaveContainerModel { timestamp, key, saveVersion,
  serializedGameData }`; `serializedGameData` comes from `JsonSaveService.TrySave` (in a HyperDrive assembly, not
  Assembly-CSharp; inner format not read yet).
- `GameSaveManager.ExportSave(...)` / `ImportSave(string)` exist: a ready-made JSON export path for the dump.
- Consequence: anything a mod changes in game state reaches Hyper Hippo's server with the next remote save.
- Backup: `reg export "HKCU\Software\Hyper Hippo Productions Ltd.\AdCap!" <file>.reg` with the game closed.
  Backups live in `%USERPROFILE%\Documents\AdCapBackups\` (outside the repo; they hold account data).
  The PlayFab copy cannot be backed up locally.

## Runtime findings (AC.Core 0.1.0, 2026-12-18)

- **Verified:** Harmony postfixes capture the live services: `GeneratorService.InitAndLoadSaveData`,
  `BasePrestigeService.LoadSaveData`, `BalanceSwitchService.Init`, and the `InventoryService` and
  `GameSaveManager` constructors. `GameSaveManager` is constructed twice at startup (the latest one is kept; the dump
  works with it).
- **Verified:** `BalanceSwitchService.ActivePlanetName` is `earth`; cash is inventory item
  `currency.earth.primary` (`InventoryService.GetModelByDefinitionID(id).Current`). Business ids:
  `GeneratorModel.Definition.ID` = `generator.earth.lemon` etc.; `GeneratorModel.ID` is a GUID.
- **Verified:** `GameSaveManager.ExportSave(new List<string>())` returns `{"shared.data|0": ..., "balance.earth|0": ...}`.
  Each value, and each block's `SerializedData` inside it, is base64 of zlib (max compression, starts `eNq`)
  JSON: `{ "Version", "Blocks": [{ "Key", "Version", "SerializedData" }], "CheckSums": [{ "Key", "CheckSum" }] }`.
  `JsonSaveService.TrySave` (`HyperDrive.VersionedSaves.Runtime.dll`) only serializes: per block
  `SerializedData = base64(zlib(JsonUtility.ToJson(handler.GetVersionedSave())))` and a checksum entry
  `{ Key = HashHelper.GetHashString(blockKey), CheckSum = HashHelper.GetHashString(SerializedData) }` (plain hash, no
  secret; checksum list shuffled). It writes nothing, so `ExportSave` is read-only. **Any future save write must
  keep these checksums valid.**
- `BasePrestigeService.GetPrestigePendingEarnings()` returns `pendingPrestigeCurrency.ToReadOnlyReactiveProperty()`:
  a new subscription per call. Read the `pendingPrestigeCurrency` field instead.
- `shared.data` holds `RegisteredPlayfabIDs` (account id), redacted in dumps.
- IMGUI keys (`Event.current` KeyDown) work; the legacy `Input` question no longer matters for AC.Core.

### AC.Speed runtime check (2026-12-18)

- FPS: Eren sees the game locked to his 180 Hz monitor by default (vsync); with AC.Speed's unlock it runs at
  600-680. (One reading of about 700 with the unlock off, right after launch, did not hold up; maybe before
  InitSteamActivity turned vsync on.) So the per-frame payout cap is about 180 × cycle seconds by default and
  about 600 × cycle seconds unlocked.
- x10 on the GENERATOR channel: the hockey countdown went 2:23 → 1:32 in about 5 s of real time.
- After 5 minutes at x10, `TimerStampSaveKey.SaveTime` in a dump was 7 s behind real UTC (the last periodic save),
  not ahead. Compare: UnityExplorer time scale 100 put it about 2 minutes ahead.
- Eren checked: speed off changes nothing; time scale 2 shows the red warning. The x2 boost countdown did not speed up at x100
  (only business `CountdownTimer`s listen to the GENERATOR channel).
- Close and relaunch at x10 kept progress (131.3 B → 155.5 B, the gain matches about 70 s of x10 play after the
  relaunch).

### AC.Auto hooks (spec 003 step 0, from decompiled code)

- `InitGeneratorUIActivity` owns the business buttons. Captured by a postfix on its private
  `BuildGeneratorViewModels` (runs again on planet switch). Its private fields give `generatorService`,
  `managerService`, `modifierService`, `unlockService`, `buyMultiplierService` and `primaryCurrencyModel` (cash).
- Buy a business: `GeneratorService.GetPredictedCost(modifierGroups[Generator].Value, {"generators", id}, model,
  owned, bonusOwned, buyState, purchaseAmount, cash, nextUnlockCost, costPostFix, isPurchasable)` sets the amount and
  returns the cost; then private `PurchaseAction(model, amount, cost, perSecond, produce)` checks cash, removes it
  and adds the units. The buy states (x1, x10, x100, Next, Max) are the private list
  `BuyMultiplierService.multiplierStates`; "Next" buys up to `UnlockService.NextUnlock[id]` (0 = no milestone
  left, then it falls back to Max).
- `GetPredictedCost` calls `nextUnlockCost.ToReactiveProperty()`: passing the live `NextUnlock` property leaves a
  subscription per call, so AC.Auto passes `Observable.Return(next)`.
- Run a business: private `ProduceAction(model)` = `Timer.ResetDuration(); IsRunning = true`.
- Managers: `ManagerService.AvailableExchangeModels` (cash ones have `Cost.ID == cash id`),
  `AttemptManagerPurchase(model, contexts)` (async; also guards on availability).
- Upgrades: `UpgradeService.AllPrimaryCurrencyUpgrades` minus `OwnedUpgrades`, `AttemptUpgradePurchase(model,
  contexts)` (async). Captured by a postfix on `UpgradeService.Init`. The game also has
  `QuickBuyUpgradeService.PurchaseAllAvailableUpgradesOfCurrency` (the "buy all" button, once unlocked).

### AC.Auto 0.1.0 runtime check (2026-12-18, Earth)

- Both hooks captured at launch (`Captured UpgradeService`, `Captured generator UI`).
- Dry run: logged "would buy 0017 for $5 Qa" once, bought nothing. Next planned: manager "discount" ($10
  tretrigintillion, far out of reach), news x15 ($15.9 Qa).
- Live: bought upgrades 0017 ($5 Qa), 0018 ($7 Qa), 0019 ($10 Qa) as each became affordable, cheapest first; then
  news x15 for $15.9 Qa, and the game shows news 225/250 (was 210/225): the milestone was reached.
- Upgrade and manager ids are internal (`0017`, `discount`); display names are a later nicety.

### AC.QoL 0.1.0 runtime check (2026-12-18)

- Earth: right click went x1 → Max → Next → x100 → x10, and the business buttons followed ("x10 satın al").
  A left click then went forward from there (x10 → x100 → Next). Right clicks next to or below the button did nothing.
- Event "Mükemmel Macera": right click went x1 → Max → x10, and a left click went x10 → Max. x100 and Next are
  locked there, and both directions skip them.

### AC.Auto 0.2.0 on an event (2026-12-18, "Mükemmel Macera")

- Run on events off: status "paused: event planet", nothing bought. On: bought event businesses with the event's
  own cash (razor, soap, dino, horse, camel, box, ...) and event cash upgrade 0004; event managers "nothing left".
- Eren also ran it on the event and saw no problems. Entering an event can show the game's tutorial and the
  "welcome back" offline popup; AC.Auto keeps buying behind them.
- The Adventures menu (Etkinlik button) has a "Mini Oyunlar" tab: the starting point for mini game bots.

### AC.Speed 0.2.0 runtime check (2026-12-18)

- Short cycles: lemon, news, car, pizza and donut were all managed with cycles under 0.1 s (they earn most of the
  income at this point). Cash gain over about 10 s: speed off +0.014 Qa, x100 +1.58 Qa, so about x110 (timing
  noise). Before 0.2.0 these businesses were not sped up.
- FPS steps held: 240 → 240, 360 → 346, 480 → 475, none → 580. "Game" (vSyncCount 1, targetFrameRate -1) read
  548 in this run with the window driven by computer use, while Eren sees 180 when he plays. Vsync may depend on
  the window state or the GPU driver; not investigated.

### Exit crash with BepInEx (2026-12-18)

- Every exit with BepInEx 5.4.23.6 loaded ends in a native crash inside `UnityPlayer.dll`, after Unity's own
  shutdown (`Input System module state changed to: Shutdown` is logged first). Crash reports:
  `%LOCALAPPDATA%\Temp\Hyper Hippo Productions Ltd_\AdCap!\Crashes\`.
- A/B on 2026-12-18 (normal window close each time): AC.Core + UnityExplorer: crash. UnityExplorer only: crash.
  BepInEx only: crash (2 of 2). BepInEx disabled (`doorstop_config.ini` `enabled = false`): clean exit (2 of 2).
  Not fixed by `UnityLogListening = false` or `HideManagerGameObject = true`. So BepInEx itself, not our mods.
- **The local save is written before the crash:** `TimerStampSaveKey.SaveTime` 18:28:40 local, crash 18:28:41.
  Progress survived crashed exits in Eren's test too. Treated as cosmetic until shown otherwise.
- Clicks reach game buttons through `InputSystemUIInputModule` (stack trace in the crash log), and UnityExplorer's
  UniverseLib keeps the `EventSystem` enabled, so AC.Core blocks clicks by clearing `EventSystem.RaycastAll`
  results while the pointer is over the menu.

### Progress rollback seen on 2026-12-18 (cause not known)

- 15:21: dump shows 250 lemon stands, cash 4.16e9; its save timestamp (`TimerStampSaveKey.SaveTime`) is
  12:23:30 UTC while the dump was taken at 12:21:14 UTC: the game clock ran ~2 min ahead. UnityExplorer's time
  scale showed `100.0` at that moment.
- The game was then closed with a normal window close and relaunched (15:26). After the relaunch: 30 lemon
  stands, cash 6.3e4, tutorial popups again. No save or load error in `Player.log` / `Player-prev.log`.
- Eren confirmed he set UnityExplorer's time scale to 100. That exit also crashed (see above), but crashed exits
  keep the local save, so the time-scale drift is the main suspect. Not proven. Spec 002 (speed) must explain and avoid this before it ships.

- `Scaffold.Times.HotTickObservable` emits `Time.deltaTime * 1e7` ticks every frame (`Observable.EveryUpdate`).
  `TimerService.StartClock` feeds every game timer (`STATE`, `GLOBAL`, `GENERATOR`, `GOLDEN_TASKS`) and
  `RealTicks` from it. So the game clock follows `Time.deltaTime`, and scaling it speeds up everything.
- `TimerService.UtcNow = now + RealTicks + nowOffset`; `now` is synced to PlayFab server time
  (`SyncWithPlayfabTime`), `nowOffset` comes from PlayerPrefs `TimeSkipped`. Save timestamps use `UtcNow`.
  Scaling `deltaTime` also pushes `UtcNow` ahead of real time; spec 002 must decide whether that matters
  (offline earnings, remote save timestamps) or scale only the `GENERATOR` timer via `TimerService.AddTime`.
- `TimerService.AddTimeToAll`, `AddTime(timer, span)` and `PlanetOfflineTime` exist (the game's own time skip).

## Candidate key classes (Assembly-CSharp; names only, all unverified)

| Class | Guess |
|---|---|
| `Scaffold.Generators.GeneratorService` | businesses ("generators"): `GetGeneratorModelList()`, `GetCashPerSecond()` (`BigDouble`), `CalculateEarnings`, `GetPredictedCost` |
| `Scaffold.Generators.GeneratorModel` | one business: `ID`, `Definition`, `InventoryItemModel` (owned count), `AutomationManagerModel` (manager), `IsRunning`, `CurrentDuration`, `Timer`, `IsAutomated()` |
| `GameController` (`BB.Game.System`) | probably the Business Blocks minigame, not the main game (inferred from the namespace) |
| `Scaffold.Inventory.InventoryService` | currencies and items: `GetPaymentEntityCurrentProperty(id)` returns `IReadOnlyReactiveProperty<BigDouble>`; `GetModelByDefinitionID(id)` |
| `CurrencyConstants` | currency ids: `primary` (cash, guess), `prestige` (angels, guess), `currency.premium` (gold, guess), `currency.upgrade`, ... |
| `AdventureService`, `AdventurePlanetModel`, `AdventureViewModel` | planets (Earth, Moon, Mars) and events |
| `ManagerService`, `ManagerModel`, `AutomationManagerModel` | managers (auto-run businesses) |
| `InitUpgradeService`, `EzUpgradeService` | upgrades, "buy all affordable" button |
| `CanAffordManager`, `BuyMultiplierButtonStateViewModel` | buy x1/x10/x100/max logic |
| `GameSaveManager`, `JsonSaveService` | save/load |
| `BusinessBlocksService` | a minigame, ignore |

Developer cheat hooks left in the build (names only, unverified): `AddHackTime`, `ChangeOfflineTimeHack`,
`HackDate`, `GrantHacks`, `DisplayHacks`, `HackHardReset`, `HackGeneratorModifierEffects`. These are worth reading
first: they show how the game itself manipulates time and currency. `HackHardReset` must never be called.

## Account and ban risk

See the risk note in `CLAUDE.md`. Research results: `docs/research/2026-12-18-modding-facts.md`.

## Logs

`Player.log` (path above) is the Unity log: engine version, Mono path, input system, PlayFab login. It holds the
PlayFab player id, so never copy it into the repo.

## Tooling state

- BepInEx 5.4.23.6 `win_x86` installed 2026-12-18. **Verified:** loads on this game; `LogOutput.log` shows
  "Running under Unity v6000.0.58", Chainloader starts, no errors.
- UnityExplorer 4.13.6 (yukieiji fork, `UnityExplorer.BepInEx5.Mono`) in `BepInEx/plugins`. **Verified:**
  initializes, uses the new Input System, "Loaded modern bundle for Unity 6000.0.58f2". F7 opens it.
- `ilspycmd` 11.3.0 (global dotnet tool). In Git Bash call `~/.dotnet/tools/ilspycmd.cmd`.
  Decompile: `ilspycmd.cmd -p -o tools/out/acs -r "<GamePath>\adventure-capitalist_Data\Managed" "<GamePath>\adventure-capitalist_Data\Managed\Assembly-CSharp.dll"`
  (1896 files, namespaces such as `Scaffold.*`, `IdleEngine.*`, `AdCapScaffold`).
- Closing: `taskkill /IM adventure-capitalist.exe` without `/F` sends a window close; the game shuts down
  cleanly (Input System shutdown lines in `Player.log`). Never use `/F`.
