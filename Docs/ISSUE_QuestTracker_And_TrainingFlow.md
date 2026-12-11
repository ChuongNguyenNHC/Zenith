# Issue: Quest & Waypoint HUD Tracker, Training Menu Flow, Guard-Walk UpperBody Fix & Safe Director Mode

**Owner:** UI / HUD / Gameplay & Tools Team  
**Target Scenes:** Zero `.unity` or `.controller` edits — runtime hooks via `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]`, `MainMenuController`, `PlayerController`, and `TrailerCinemaDirector`.

---

## 1. Gap Analysis Before Implementation
1. **No In-World Objective / Waypoint Guidance:** Players entering `Stage1_MountainForest`, `Stage2_SunburnRidge`, or `ZenithUnity` had no compact Quest Card or 3D floating waypoint directing them to Master SuFu, Ancient Relic Chests, Inventory relic attunement (`[Tab]`), shade/cooling shelter, or summit landmarks without spoiling upcoming stages.
2. **MainMenu lacked a direct Dojo Training entry:** `MainMenuController.play` previously launched `ZenithUnity` directly instead of routing new players into `Stage1_MountainForest` after the opening intro, while experienced players needed a fast `TRAINING / LUYỆN TẬP` button straight into `ZenithUnity`.
3. **Guard-Walk Leg Freeze:** Holding Guard while moving (`IsGuarding && CurrentPlanarSpeed > 0.12f`) kept the full-body `Guard_Idle` state active on Base Layer without blending lower-body locomotion and `UpperBody` guard stance.
4. **Unprotected Trailer Hotkeys:** `F6`–`F11` and `O` in `TrailerCinemaDirector` were always live in gameplay and disabled `PlayerInput.enabled` directly when entering Free-Cam/Dolly.

---

## 2. Deliverable A — Ink & Ember Quest Tracker & 3D Waypoint (`Assets/Scripts/UI/HUD/ZenithQuestTrackerUI.cs`)
- **Auto-Spawn:** Registers via `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]` and `SceneManager.sceneLoaded`, spawning `ZenithQuestTrackerUI_Auto` whenever `FindAnyObjectByType<PlayerController>() != null` (zero scene edits).
- **Top-Left Quest Card (`QuestCard`):**
  - `anchorMin = anchorMax = (0, 1)`, `pivot = (0, 1)`, `anchoredPosition = (24, -74)`, `sizeDelta = (340, 96)` in a `1920×1080` `ScaleWithScreenSize` (`matchWidthOrHeight = 0.5`) overlay canvas (`sortingOrder = 38`).
  - Positioned `14px` clear below `ZenithGameplayHUD`'s `CornerHintPill` (`y = -18..-60`) and `910px` from the bottom edge, staying completely clear of `BottomLeftVitals` (`VitalsBacking`) even at `130%–135%` HUD scale.
  - **Ink & Ember styling:** `#09080C` (`alpha 0.84`) obsidian fill, `1px` antique-gold (`#E5A93C`) border, `3px` left vermilion (`#E03A24`) brush accent bar, Cormorant Garamond header title, Be Vietnam Pro objective copy with gold diamond bullet, and top-right distance/keybind badge (`48m`, `[Tab]`, etc.).
- **3D Floating Waypoint Marker (`WaypointMarker`):**
  - Projects `worldTargetPos + Vector3.up * worldTargetYOffset` via `Camera.main.WorldToScreenPoint` into canvas space, handles behind-camera targets (`screenPos.z < 0`) by inverting and projecting onto the safe edge, and clamps inside `64px` screen-edge margins.
  - Displays a pulsing rotated gold diamond with obsidian center and vermilion ember core, plus a dark-backed meter readout (`48m`).
  - Smoothly fades alpha when within `4.0m` down to `0` at `<= 1.5m`.
- **Clean Auto-Hide:** Fades `CanvasGroup.alpha` smoothly to `0` whenever any of the following is true:
  - `TrailerCinemaDirector.IsHudHidden`
  - `IntroCutscenePlayer.IsPlaying`
  - `PauseMenuController.IsPaused`
  - `PlayerController.IsInventoryOpenAny`
  - `MasterNpcDialogueUI.IsOpen`
  - `MasterSkillLearnUI.IsOpen`
  - `AccessoryUpgradeUI.IsOpen`
  - `player == null || (player.Health != null && player.Health.IsDead)`
- **Bilingual (VI / EN) & Spoiler-Free Progression (`GameSettingsService.Data?.languageCode`):**
  - **`Stage1_MountainForest` (`MOUNTAIN SANCTUARY` / `SƠN TRANG TĨNH MỊCH`):**
    1. *Seek Master SuFu at the Mountain Teahouse* (`MasterNpcInteractable`; advances on interaction, dialogue/skill/upgrade UI open, proximity `< 3.5m`, or chest/relic progress).
    2. *Search for an Ancient Relic Chest* (nearest unopened `LootChest`; completes when `PlayerInventoryService.OpenedChestCount > 0`).
    3. *Attune a Relic in Inventory `[Tab]`* (completes when `PlayerInventoryService.EquippedCount > 0`).
    4. *Ascend deeper beyond the mist* (tracks `BossArenaPortalInteractable` if present, or `(0, 0, 160)`).
  - **`Stage2_SunburnRidge` (`BENEATH THE ZENITH SUN` / `DƯỚI ÁNH THIÊN ĐỈNH`):**
    1. *Brave the scorching sun & seek shade* (uses `PlayerSunburnController` + nearest `SunShadeCanopy`/`WaterJarInteractable` or waystation fallback `(-114, 6.5, -76)`).
    2. *Reach the Sundial Summit* (tracks `SundialGnomonRotator` or `(0, 19.5, 170)`).
  - **`ZenithUnity` (`DOJO TRAINING` / `LUYỆN VÕ ĐƯỜNG`):**
    1. *Practice Combos, Parry, & Relics `[Tab]`* (tracks nearest `SparringEnemy` or `MasterNpcInteractable`).
    2. *Approach the Crucible Gate when ready* (tracks `BossArenaPortalInteractable` once a chest is opened and a relic is equipped).

---

## 3. Deliverable B — MainMenu Play & Training Flow (`Assets/Scripts/UI/Menu/MainMenuController.cs`)
- **`play` Button:** Plays the spoiler-free comic intro (unless skipped for tests) and loads `Stage1_MountainForest`.
- **`training` Button (`public Button training { get; private set; }`):**
  - Runtime-instantiated from `play` in `Awake()` (`name = "training"`), inserted right below `play`.
  - Strips `LocalizedTMPText` and updates dynamically on `GameSettingsService.OnSettingsChanged` (`"TRAINING"` in EN / `"LUYỆN TẬP"` in VI).
  - Shifts lower navigation buttons (`options`, `quit`) down by `step = Mathf.Max(height + 16f, existingStep)` (or calls `LayoutRebuilder.ForceRebuildLayoutImmediate` when a `LayoutGroup` is present) to guarantee zero overlap.
  - Routes directly to `ZenithUnity` with `skipIntro: true`.
- **Verification Coverage (`Assets/Tests/PlayMode/ZenithUITests.cs`):** Updated `MenuSettingsAndPlayReachPausableGameplay` for `Stage1_MountainForest` + button spacing/localization checks, and added `TrainingButtonSkipsIntroAndLoadsZenithUnity`.

---

## 4. Deliverable C — Guard-Walk UpperBody Animation Fix (`Assets/Scripts/Player/PlayerController.cs`)
- **Root Cause:** In `PlayerAnimator.controller`, the `UpperBody` layer uses `UpperBodyMask` with `Fight_Idle` (no dedicated `Guard_Idle` state on layer 1).
- **Fix across `BeginGuard`, `EndGuard`, `PlayGuardImpactFeedback`, and `UpdateAnimator`:**
  - When `IsGuarding && CurrentPlanarSpeed > 0.12f` (and not playing `Guard_Hit`): Base Layer drives `LockOnLocomotion` (or `Locomotion` fallback) with `Speed = Mathf.Clamp01(planarSpeed / walkSpeed)`, `MoveX`, and `MoveZ`, while `UpperBody` layer blends smoothly to `1.0f` (`Guard_Idle` if present on layer 1, otherwise `Fight_Idle`).
  - When `IsGuarding && CurrentPlanarSpeed <= 0.12f`: Base Layer holds full-body `Guard_Idle` with `UpperBody` weight blended down to `0.0f`.
  - Preserves `Guard_Hit` impact feedback (resets `UpperBody` weight to `0f` cleanly), parry timing (`parryWindowTimer`), Avoid, Dodge, and Guard Break.

---

## 5. Deliverable D — Safe Dev Director Mode (`Assets/Scripts/Camera/TrailerCinemaDirector.cs`)
- **Default-OFF Gate:** `IsDirectorModeEnabled` defaults to `false`.
- **Hotkey Toggle:** `Ctrl+Shift+F12` toggles `EnableDirectorMode(bool)` (calling `ResetAll()` when disabled), gating `F6`–`F11` and `O` away from regular gameplay.
- **Non-Destructive Input Lock:** Free-Cam and Dolly use `PlayerController.SetCinematicLock(bool)` instead of toggling `PlayerInput.enabled = false`, ensuring player movement/input works cleanly upon exiting Free-Cam/Dolly.
- **Verification Coverage (`Assets/Tests/PlayMode/IntroCutsceneAndTrailerPlayModeTests.cs`):** Enables Director Mode explicitly during tests, resets it in `[TearDown]`, and verifies `!playerCtrl.IsCinematicLocked && playerInput.enabled` after exiting Free-Cam.

---

## 6. Deliverable E — Campaign Progression, Story-Aware Master SuFu, 4-Tab Relics/Bag/Skills/Quests `[J]`, and Save/Load (`Continue` / `Pause Save`)

### 6.1 Problem Addressed
1. **Master SuFu felt like a bare vendor on first meeting:** Even though Quest Step 1 told players to talk to Master SuFu at the teahouse, opening him jumped straight to skill/relic buttons without narrative exposition.
2. **Cluttered `[Tab]` screen & over-geared New Game:** Starting a campaign handed out 2 free accessories and 5,000 gold upfront while stuffing consumables, materials, 6 relic tiles, and stats into a single busy screen without a Quest Journal or Save/Load persistence.

### 6.2 Architecture (Zero Scene/Prefab/Controller Edits)
- **Campaign Progression & Key Items (`Assets/Scripts/Inventory/ZenithProgressionState.cs`):**
  - Tracks `HasSpokenToMasterStory`, `HasDefeatedLavaBoss`, `HasVisitedStage2`, `HasExperiencedStage2Shade`, `TrackedQuestId` (`main_zenith` / `side_relics` / `side_mastery`), and Story Key Items (`scroll_zenith`, `broken_sundial`).
  - `MarkLavaBossDefeated()` (wired via `BossOutcomeOverlay.Win()`) awards `broken_sundial` + `ember_bracer` (+600 gold, 2 Tier-II stones) and auto-saves.
- **0-Relic Campaign Boot (`PlayerInventoryService.ResetForNewCampaign`):**
  - Legacy `ResetToDefaults()` remains intact for unit tests (`ChestAndInventoryPlayModeTests`, `InventoryPresentationPlayModeTests`, `SkillLearningPlayModeTests`).
  - Starting Play / Stage 1 resets inventory cleanly to `0` owned relics, `350` gold, `2` Tier-I stones, and light starter consumables (`2/1/1/2`).
- **Story-Aware Master SuFu (`Assets/Scripts/NPC/MasterNpcDialogueUI.cs`):**
  - First interaction in `Stage1_MountainForest` opens a 4-page bilingual (`vi`/`en`) story briefing explaining the stalled Zenith sun, forest canopy shelter, and slumbering embers below—before gifting **Cuộn Trúc Thiên Đỉnh (`scroll_zenith`)** + **Ngọc Bội Thanh Tâm (`jade_pendant`)**.
  - Adds choice `[3] Hỏi chuyện Thiên Đỉnh` / `Ask about Zenith` for ongoing contextual guidance.
- **4-Tab Ink & Ember Menu (`Assets/Scripts/UI/Inventory/InventoryPanelUI.cs` & `[J]` in `PlayerController.cs`):**
  - **`Phụ Kiện / Relics` (`[Tab]`):** Clean 2-column layout featuring **2 Equipped Loadout Slots** + mystery-silhouetted unowned tiles in the 6-relic vault + Selected Relic Detail & Live Character Stats.
  - **`Túi Đồ / Bag`:** Dedicated backpack separating Quick Consumables, Upgrade Stones & Sun Gold, and Story Key Items (`scroll_zenith`, `broken_sundial`).
  - **`Chiêu Thức / Techniques`:** Master martial-arts roster & 8-slot combat bar (`Q–V`).
  - **`Nhiệm Vụ / Quests` (`[J]`):** Dedicated Genshin-style Quest Journal with 3 quests, spoiler-free step checklists (`✓` / `◆` / `◇`), rewards, and live HUD tracking (`ZenithQuestTrackerUI.cs` now removes proximity auto-skip and updates dynamically from `ZenithProgressionState.TrackedQuestId`).
- **Atomic JSON Save/Load (`Assets/Scripts/Inventory/ZenithSaveService.cs`, `MainMenuController.cs`, `PauseMenuController.cs`):**
  - Auto-saves on key campaign transitions, chest loot, Master story/skill/upgrade milestones, and provides manual **`LƯU GAME / SAVE GAME`** in `[Esc]` Pause Menu (`PauseMenuController.saveButton`).
  - When a save exists, `MainMenuController` dynamically adds **`TIẾP TỤC / CONTINUE`** above **`TRÒ CHƠI MỚI / NEW GAME`**, restoring scene, transform, quests, key items, consumables, stones, relics, and learned skills.
- **Verification Coverage (`Assets/Tests/PlayMode/QuestSaveAndMasterStoryPlayModeTests.cs`):**
  - Isolated via `ZenithSaveService.EditorTestSavePath` (`zenith-ui-save` isolation also added to `ZenithUITests.cs`) testing all 5 flows end-to-end without touching real save files.
