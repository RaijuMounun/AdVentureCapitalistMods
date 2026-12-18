# Modding facts research (2026-12-18)

Web research summary, done by a research subagent. Confidence labels are the researcher's. Anything here that
matters for code is re-checked on Eren's machine before we rely on it.

## Loader

- **BepInEx 5.4.23.x** is the stable line for Mono games. 5.4.23.5 notes: "v5: Fix log writer errors for Unity 6",
  so 5.4.23.5 or later is the minimum. Latest found: 5.4.23.6. Source: https://github.com/bbepis/BepInEx/releases
- Use the **win_x86** zip (the game is 32-bit). Exact asset name to confirm on the release page.
- No source confirms BepInEx 5 on a 32-bit Unity 6 Mono game specifically: **verify at first launch** (medium confidence).
- BepInEx 6 is pre-release (6.0.0-pre.2) and says BepInEx 5 plugins do not work with it yet. Not needed for Mono.
- MelonLoader 0.7.3: no source confirms Mono Unity 6 x86; its Unity 6 fixes are IL2CPP-side. Unverified here.

## The progress reset

- 2026-10-22 Hyper Hippo announced a Steam update bringing the PC game to parity with mobile; progress and shop
  purchases do not carry over.
  https://steamstore-a.akamaihd.net/news/externalpost/steam_community_announcements/1847286114033607
- 2026-11-04 technical article: the game was rewritten, so transfer is impossible. **The old save stays playable on
  the legacy version: Steam > Properties > Game Versions & Betas.** No account sync with mobile at launch.
  https://steamstore-a.akamaihd.net/news/externalpost/steam_community_announcements/1848557880480942
- Hotfix v9.30.2: "progress not being saved upon game closure" (saves can be lost; back up before experiments).
  https://api.steampowered.com/ISteamNews/GetNewsForApp/v2/?appid=346900&count=12&maxlength=700

## Anti-cheat and ban risk

- No documented anti-cheat and no reported bans for mods or Cheat Engine (absence of evidence, medium confidence).
- Terms of Use forbid modifying the game and allow suspension at Hyper Hippo's discretion.
  https://hyperhippo.com/terms-of-use/
- Events and leaderboards are shared with mobile players and server-side; a developer forum reply (2019) shows no
  leniency for event cheaters. https://steamcommunity.com/app/346900/discussions/0/135512931353047733
- Gold, purchases and events almost certainly sync through PlayFab (inference, not sourced).

## Existing mods

- https://github.com/DragoonX6/AdCap.AutoClicker.Plugin: old UnityInjector/ReiPatcher plugin for the pre-rewrite
  Mono build (hooks `LoadingScreenUI.Awake`). Probably stale after the rewrite.
- WeMod and other trainers exist, probably for the legacy build. No BepInEx or MelonLoader plugins found.
