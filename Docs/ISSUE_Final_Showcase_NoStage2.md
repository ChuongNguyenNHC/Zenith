# Issue: Final Showcase (Stage-2-Free), Boss Victory Combat Record, Thiên Đỉnh Quyền & Windows x64 Verification

**Branch:** `dai/final-showcase-no-stage2` (based on `16507a4`)  
**Scope:** Verify clean removal of Stage 2 from the shipped build, add Boss Victory Combat Record + S/A/B Ranking (`BossOutcomeOverlay`), add **Thiên Đỉnh Quyền** (*Zenith Ascension Strike*) additive combat payoff (`ZenithAscensionStrikeController`), pass the full PlayMode verification gate (`0 Failed`), and export the Windows x64 standalone + itch.io build.

---

## 1. Stage-2-Free Build Audit
Confirmed on `dai/final-showcase-no-stage2`:
- **`ProjectSettings/EditorBuildSettings.asset`:** Contains strictly the 4 shipped scenes:
  1. `Assets/Scenes/MainMenu.unity`
  2. `Assets/ZenithUnity.unity`
  3. `Assets/Scenes/Stage1_MountainForest.unity`
  4. `Assets/Scenes/LavaBossArena.unity`
- **`Assets/Scripts/Bonfire/BonfireCatalog.cs`:** Defines only `BonfireRegion.MasterSanctum` and `BonfireRegion.MountainForest` checkpoints (`0` Stage 2 entries).
- **`Assets/Scripts/Bonfire/BonfireCheckpointService.cs`:** Fallback origin/respawn routing targets `Stage1_MountainForest` (with `ZenithUnity` preserved for Dojo runs).
- **`Assets/Scenes/Stage1_MountainForest.unity`:** `BossArenaPortal` (`BossArenaPortalInteractable`) is active (`m_IsActive: 1`) and unlocked, targeting `LavaBossArena`.
- **`Assets/Editor/ZenithMultiPlatformExporter.cs`:** `ShippedScenes` includes strictly the 4 shipped scenes above (`MainMenu`, `ZenithUnity`, `Stage1_MountainForest`, `LavaBossArena`).
- **`Assets/Scripts/Inventory/ZenithSaveService.cs`:** `MigrateRetiredCheckpoints` relocates legacy V1 saves from retired `Stage2_SunburnRidge` / `Stage2_SunburnGym` safely back to `Stage1_MountainForest`.

---

## 2. Implemented Features

### A. Boss Victory Combat Record & Rank Card (`Assets/Scripts/UI/Boss/BossOutcomeOverlay.cs`)
- **Live Metric Tracking (`Start()` -> `Win()` / `Lose()`):**
  - `FightDurationSeconds`: increments in `Update()` only while `!finished && Time.timeScale > 0f`, formatted `MM:SS` via `FormatDuration`.
  - `PerfectParryCount`: subscribed to `PlayerController.OnParryVisual`.
  - `PerfectAvoidCount`: subscribed to `PlayerController.OnPerfectAvoidVisual`.
  - `StructureBreakCount`: subscribed to `LavaBossController.OnStructureBreak`.
- **Rank Calculation (`ComputeRank` / `ComputedRank`):**
  - `"S"`: `((parries + avoids) >= 6 && elapsed <= 180f) || (breaks >= 2 && (parries + avoids) >= 4)`
  - `"A"`: `(parries + avoids) >= 3 || breaks >= 1`
  - `"B"`: fallback rank
- **Ink & Ember Victory Stats UI (`VictoryStatsCard`):**
  - Built inside `Outcome` using `ZenithInkTheme` (`ObsidianSurface`, `ObsidianSlot` rank badge, `Vermilion` accent, `ApplyFont`), with `raycastTarget = false` on all card graphics and zero `RectTransform` overlap with `title`, `continueJourney`, `retry`, or `menu`.
  - Synced live across VI/EN (`GameSettingsService.OnSettingsChanged`, `LocalizationService.OnLanguageChanged`).
  - Hidden on `Lose()`, with all event subscriptions cleanly unsubscribed in `OnDestroy()`.
- **Test Coverage:** `Assets/Tests/PlayMode/BossVictoryStatsPlayModeTests.cs` (`4/4` passed).

### B. Thiên Đỉnh Quyền / Zenith Ascension Strike (`Assets/Scripts/Combat/ZenithAscensionStrikeController.cs`)
- **Non-Invasive Auto-Attach:** Registers via `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]` and attaches once (`[DisallowMultipleComponent]`) when `PlayerController` exists in `Stage1_MountainForest`, `LavaBossArena`, or `ZenithUnity`.
- **Dual Activation Modes:**
  - **Sunburn-Active Mode (`Stage1_MountainForest`):** When `PlayerSunburnController` is active and `CurrentTier == SunburnTier.ScorchedEdge`, `OnParryVisual` triggers **Thiên Đỉnh Quyền** and vents heat via `ApplyCooling(50f, 1.5f)`.
  - **Arena / Non-Sunburn Mode (`LavaBossArena` / `ZenithUnity`):** When `PlayerSunburnController == null || !IsActive`, `OnParryVisual` and `OnPerfectAvoidVisual` build `ArenaChargeCount` (`0 -> 3`), triggering at `3` and resetting to `0`.
- **Payoff & Cleanup:**
  - Displays Ink & Ember calligraphic flash overlay (`"THIÊN ĐỈNH"` VI / `"ZENITH"` EN; `0.08s` fade-in -> `0.55s` hold -> `0.35s` fade-out) with `raycastTarget = false` on all `Graphic`s and `blocksRaycasts = false`.
  - Spawns a brief vermilion ember burst (`Destroy(..., 1.2f)`), safely triggers `CombatAudioController.PlayCritCounter()`, calls `player.GrantCritCounter()`, and activates `IsAscensionEmpowered` (`4.0s`).
  - Exposes read-only `TriggerCount`, `ArenaChargeCount`, `IsAscensionEmpowered`, `IsBannerVisible`, `LastBannerText`, and cleans up all event handlers, UI, and particle bursts in `OnDestroy()`.
- **Test Coverage:** `Assets/Tests/PlayMode/ZenithAscensionStrikePlayModeTests.cs` (`4/4` passed).

---

## 3. Verification Results

### Unity PlayMode Suite (`Logs/FinalShowcase_PlayMode.xml`)
- **Command:** `Unity.exe -batchmode -nographics -projectPath "." -runTests -testPlatform PlayMode -testFilter "BossVictoryStatsPlayModeTests;ZenithAscensionStrikePlayModeTests;ZenithPlayModeTests;LavaArenaMechanicsPlayModeTests;BonfireWaystonePlayModeTests;Tier1_CutsceneTrailerAndR5E2ETests" -testResults "Logs/FinalShowcase_PlayMode.xml" -logFile "Logs/FinalShowcase_PlayMode.log"`
- **Exit Code:** `0` (`60 / 60` Passed, `0` Failed, `0` Inconclusive, `0` Skipped)
  - `BossVictoryStatsPlayModeTests`: `4/4` Passed
  - `ZenithAscensionStrikePlayModeTests`: `4/4` Passed
  - `ZenithPlayModeTests`: `20/20` Passed *(after aligning `SprintClipName` in `ZenithPlayModeTests.cs:11` with `PlayerAnimator.controller`'s `Armature|Sprint_Loop`)*
  - `LavaArenaMechanicsPlayModeTests`: `7/7` Passed
  - `BonfireWaystonePlayModeTests`: `9/9` Passed
  - `Zenith.E2E.Tier1_CutsceneTrailerAndR5E2ETests`: `16/16` Passed

### Windows x64 Standalone Build (`Logs/Build_Windows.log`)
- **Command:** `Unity.exe -batchmode -quit -projectPath "." -executeMethod ZenithMultiPlatformExporter.ExportWindowsFromCli -logFile Logs/Build_Windows.log`
- **Result:** `Build Finished, Result: Success.` (`StandaloneWindows64 SUCCEEDED in 1043.6s (1091.9 MB)`, `4` scenes)
- **Verified Outputs:**
  - `Builds/Windows_x64/Zenith.exe` — `667,136` bytes (`0.64 MB`)
  - `Builds/Zenith_Windows_x64_itchio.zip` — `348,006,536` bytes (`331.88 MB`)

---

## 4. Git Hygiene
- Restored batchmode-dirtied `Assets/MapAssets/Chinese_Teahouse_V1/Chinese_Teahouse/qa/*.log.meta` and `ProjectSettings/ProjectSettings.asset`.
- Verified `UNITY_DIFF_COUNT=0` (`0` `.unity` scene modifications).
