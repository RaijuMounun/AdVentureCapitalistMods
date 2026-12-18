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
| Big numbers | custom type from `BigMath.Runtime.dll` (game DLL) | file present; how cash is stored is **unverified** |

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
| Where the new save lives | **unknown**: no local `.sav`, nothing new in Steam Cloud. Candidates: PlayFab (server), PlayerPrefs (registry), or written only on exit | listing; find in spec 001 step 0.5 |
| Save code | `GameSaveManager`, `GameSaveModel`, `GameSaveContainerModel`, `JsonSaveService`, `AdCapSnapshotUtility`, `HyperDrive.VersionedSaves.Runtime` | type names in `Assembly-CSharp.dll`; behaviour **unverified** |

The old Steam Cloud saves predate the update that reset progress. Do not touch them by hand.

## Candidate key classes (Assembly-CSharp; names only, all unverified)

| Class | Guess |
|---|---|
| `GameController` | central controller |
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

- Nothing installed yet. Plan: BepInEx 5 (x86) in the game folder, UnityExplorer (BepInEx 5 Mono build) for
  live inspection, ILSpy (`ilspycmd`) for decompiling into `tools/out/` (gitignored).
