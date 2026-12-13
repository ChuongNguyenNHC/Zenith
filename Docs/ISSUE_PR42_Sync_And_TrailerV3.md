# ISSUE: Sync PR #42 & Render Trailer v3 (Layered SFX + BGM)

- **Branch:** `dai/pr42-sync-and-trailer-v3` (branched from `origin/main` `90fd8c5` — Merge pull request #42 from `ChuongNguyenNHC/issue_combat`)
- **Primary Deliverables:**
  - PR #42 compatibility & test fixes (zero `.unity` scene edits)
  - Visual-QA-verified 1080p 24fps H.264 + AAC stereo trailer: `Logs/Trailer/ZENITH_Trailer_v3.mp4` (`25.85 MB`, `31.00s`, `744` frames, `16` synced SFX cues)

---

## 1. PR #42 Sync & Bug Fixes (10 Tracked Files)

All changes preserve Khang & Chuong's PR #42 features (`Stage 1` canopy shade vs open-sun Sunburn, 4-weapon enemy archetypes, 18-move `SifuComboResolver`, `DirectionalAttackIndicatorHUD`, `StagePerformanceOptimizer`, `MapBoundaryClamp`, matte `alpha 0.98-1.00` SIFU UI + `BarlowCondensed-ExtraBold SDF`) and touch **0 `.unity` scene files**:

1. **`Assets/Scripts/UI/Menu/MainMenuController.cs`**
   - Consumed `PlaytestSceneLoader` cleanly as a single-shot override before invoking it, preventing aborted combat tests on third-party headless noise from leaking `"LavaBossCombat"` into downstream UI/journey tests.
2. **`Assets/Scripts/UI/Settings/LocalizationService.cs` & `Assets/Scripts/UI/Cutscene/IntroCutscenePlayer.cs`**
   - Aligned Stage 1 canopy shade vs open-sun `Sunburn` lore across VI/EN (`npcStoryPage2` and `IntroBeats[1]`) while keeping the intro narrative 100% spoiler-free.
3. **`Assets/Tests/PlayMode/ChestAndInventoryPlayModeTests.cs`**
   - Removed the obsolete curved swing-arc VFX assertion (disabled by PR #42's `SifuComboResolver`), while keeping melee hit impact VFX and parry/block/dodge/guard-break VFX+SFX checks intact.
4. **`Assets/Tests/PlayMode/LavaArenaMechanicsPlayModeTests.cs`**
   - Updated critical-hit damage assertions in `PerfectParryGrantsAndConsumesOneCriticalMeleeHit` and `PerfectAvoidCriticalReplacesRatherThanStacksAvoidBonus` to validate `>= 1.5x` (`< 2.5x` non-stacking) single-hit consumption under PR #42 combo scaling.
5. **`Assets/Tests/PlayMode/E2E/E2ETestHarness.cs`**
   - Updated `IsTransparentBlackColor` alpha tolerance to `<= 1.00f` to accept PR #42's matte obsidian SIFU HUD/Inventory panels while keeping strict RGB darkness bounds.
6. **`Assets/Tests/PlayMode/ZenithPlayModeTests.cs`**
   - Fixed `LockOn_TogglesStrafesBreaksForSprintCyclesTargetsAndUnlocks` line 911: replaced `Assert.AreNotEqual(firstLocked, player.LockedTarget, ...)` with `Assert.AreNotSame(...)` because `UnityEngine.Transform` implements `IEnumerable`, causing NUnit to compare two childless enemy `Transform`s as equal empty collections (`<empty> == <empty>`).
7. **`Assets/Tests/PlayMode/E2E/Tier1_CutsceneTrailerAndR5E2ETests.cs`**
   - Updated `F13_RenderTrailerMp4Script_ExistsAndSupportsTrailerV2Output` and `F13_TrailerV2OutputFile_ExistsNonEmptyWithValidMp4Signature` to support `ZENITH_Trailer_v3.mp4` + `trailer_cues.json` (with `v2` fallback).

---

## 2. Trailer v3 Pipeline, Visual QA Fixes & Audio Mixing

1. **`Assets/Tests/PlayMode/AutoTrailerCapturePlayModeTests.cs`** (strictly gated behind `-recordZenithTrailer`):
   - Added `TrailerCueEntry` / `TrailerCueManifest` serialization to write `Logs/Trailer/trailer_cues.json` (`fps=24`, `totalFrames=744`, `crossfadeFrame=294`, `16` SFX cues covering Intro Confirm, `SifuComboResolver` follow-up swings/hits, Guard Break, Parry, Crit Counter, Inventory UI clicks, LavaBoss Slam/Roar/PillarShatter, Dodge, and Outro Confirm).
   - Fixed three framing issues spotted on the first Trailer v3 GPU render pass:
     - Guarded every loop in `CaptureMainMenuIntroHighlights` with `IntroCutscenePlayer.IsPlaying` and tightened settle/hold cadence so panel 5 transitions cleanly into the Intro Title Beat (`frame_00072`–`00077`) with zero black frames.
     - Lowered `CaptureStage1Sweep` camera altitude under the PR #42 Stage 1 courtyard canopy overhang and glided forward into the sunlit clearing (`frame_00095`, `frame_00150`), eliminating horizontal roof beam occlusion.
     - Added dynamic `CharacterController` foot-lift and tightened camera look-target tracking in `CaptureStage2SunburnSweep` (`frame_00245`) so the protagonist stays grounded and clearly framed heading into the Sunburn canyon.
2. **`Tools/render_trailer_mp4.py`**:
   - Updated default output to `Logs/Trailer/ZENITH_Trailer_v3.mp4` and added `--cues-json` (`Logs/Trailer/trailer_cues.json`) + `--no-sfx`.
   - Normalized BGM (`BGM_MainMenu.mp3` -> `BGM_Boss_Phase2.mp3` crossfaded at `crossfadeFrame`) and delayed stereo SFX stems via `adelay`, `amix`, and `alimiter=limit=0.95`.
   - Verified rendered output streams (`imageio_ffmpeg` `ffmpeg`):
     - File size: `27,102,722` bytes (`25.85 MB`), valid `ftyp` MP4 container
     - Video: `h264 (High)`, `yuv420p`, `1920x1080`, `24 tbr` (`31.00s`, `744` frames)
     - Audio: `aac (LC)`, `44100 Hz`, `stereo`, `194 kb/s`
     - `ffmpeg -v error -i Logs/Trailer/ZENITH_Trailer_v3.mp4 -f null -` decoded with exit code `0`.
   - Deleted temporary PNG frames in `Logs/Trailer/Frames/` immediately after MP4 verification.

---

## 3. Verification Matrix & Git Hygiene

| Check | Scope | Command / Artifact | Result |
| --- | --- | --- | --- |
| PR #42 Baseline EditMode | Stage 2 Sunburn World EditMode gates | `Logs/PR42_Baseline_EditMode.xml` | **6 / 6 Passed** (`0 Failed, 0 Skipped`) |
| PR #42 Baseline PlayMode | Full PlayMode baseline on `90fd8c5` | `Logs/PR42_Baseline_PlayMode.xml` | **315 / 325 Passed** (`10 Failed, 0 Skipped`) |
| PR #42 Sync Verification | 14 targeted UI, E2E, Inventory, Arena, Bonfire suites | `Logs/PR42_SyncVerify_PlayMode.xml` | **147 / 148 Passed** (only `ZenithPlayModeTests.LockOn`) |
| LockOn Assertion Fix Verify | `ZenithPlayModeTests` full suite | `Logs/Verify_ZenithPM.xml` | **20 / 20 Passed** (`0 Failed, 0 Skipped`) |
| Trailer v3 SFX+BGM Selftest | Procedural Ink & Ember + 2 SFX cues | `python Tools/render_trailer_mp4.py --selftest` | **`MP4_SELFTEST_OK` (`48/48` frames, `sfx=2`)** |
| Trailer v3 GPU Frame Capture | `AutoTrailerCapturePlayModeTests -recordZenithTrailer` (no `-nographics`) | `Logs/TrailerV3CaptureResults.xml` | **1 / 1 Passed** (`744` frames, `16` cues) |
| Final Trailer & E2E Regression | `Tier1_CutsceneTrailerAndR5E2ETests;IntroCutsceneAndTrailerPlayModeTests` | `Logs/PR42_TrailerVerify.xml` | **19 / 19 Passed** (`0 Failed, 0 Skipped`) |

- **Git Hygiene Verified:** Restored batchmode-dirtied `Assets/MapAssets/Chinese_Teahouse_V1/Chinese_Teahouse/qa/*.log.meta`, `Assets/Materials/Campaign/Campaign_Weapon_WarHammer.mat`, `Packages/packages-lock.json`, and `ProjectSettings/ProjectVersion.txt`. `UNITY_DIFF_COUNT=0` (no `.unity` scene files modified).
