# Spec Delta: Full Campaign Encounters, Real Enemy AI, Sunburn Relic Economy & Multi-Platform Export (`sunburn-encounters-and-loot`)

Status: **Implemented, Hardened & Verified** (`SunburnEncountersAndLootPlayModeTests` 12/12, EditMode **6/6**, Full PlayMode **109/109**, Visual **22/22**, Windows x64 + itch.io `.zip` Export Verified)

## Objective

Upgrade ZENITH into a **complete, shippable multi-stage action-RPG campaign** (zero empty markers, zero T-pose enemies, zero prototype debug text, multi-platform ready):

1. **Connected Full Campaign Flow:** Seamlessly link every playable stage through Ink & Ember `StageTransitionPortal` archways + calligraphic `ZoneTitleBannerUI` banners:
   `MainMenu → ZenithUnity (Dojo Hub: Master SuFu + Boss Portal + Stage 1 & Stage 2 Portals) ⇄ Stage1_MountainForest (8 Forest camps / 23 enemies + Return & Summit Portals) → Stage2_SunburnRidge (10 Desert camps / 26 enemies + 8 chests + 6 supply caches + Return & Boss Summit Portals) → LavaBossArena (Final Boss: Nham Ma)`.
2. **Real Rigged Humanoid Enemy Archetypes, Grounded 8-Way Locomotion & Live HP Feedback:** 6 archetypes (3 Desert + 3 Forest) built from ZENITH's 3 rigged humanoid character models (`RiggedNinja.fbx`, `RiggedEne2.fbx`, `Enemy3F.fbx`) — **guaranteed `ModelImporterAnimationType.Human` + generated valid Humanoid Avatars (`EnsureEnemyFbxHumanoidAvatars`) to eliminate T-pose** — using upgraded `EnemyAnimator.controller` with **8-way 2D Freeform Directional `CombatLocomotion` (`MoveX`, `MoveZ`: `Fight_Idle` + 8-way `HumanM@Walk01_*` + 4-way `HumanM@Run01_*`) + real displacement velocity & stride-matched `animator.speed`** (eliminating movement sliding/ice-skating!), sprite-backed overhead HP + delayed gold damage trail + Structure micro-bars AND top-center `ZenithGameplayHUD` enemy HP + Structure bars (always backed by a valid Sprite so `Image.Type.Filled` shrinks immediately on every hit!), `AttackWarningSignal`, and an **anti-gank Attack Token coordinator** (`EncounterZoneController`). Strictly **NO enemy Sunburn**.
3. **Production Relic & Item Economy (8 Total Relics):**
   - 2 brand-new Stage 2 Sunburn Relics (*Quạt Ngọc Tị Hỏa* `jade_sun_fan` & *Nhật Luân Khuyên* `solar_crown_ring`) with 1024×1024 transparent Ink & Ember artwork (`Assets/UI/Art/Accessories/Art_Relic_JadeSunFan.png`, `Art_Relic_SolarCrownRing.png`) wired across `PlayerInventoryService` (exact 2-owned / 0-equipped baseline preserved), `InventoryPanelUI`, `AccessoryUpgradeUI`, `ZenithGameplayHUD`, `LootToastUI`, and `LocalizationService` (VI/EN).
   - 8 curated Stage 2 chests unlocking all 4 classic relics (`tiger_beads`, `void_sigil`, `thunder_ring`, `iron_gourd`) + both new Sunburn relics, plus 3D magnetized `WorldLootPickup` supply caches & enemy drops.
4. **Universal Death & Multi-Platform Export Pipeline:**
   - Smooth death collapse (`PlayerController.HandlePlayerDied` / `UpdatePlayerDeathCollapse`) + Ink & Ember `PlayerDeathOverlayUI` for all non-boss stages.
   - Cross-platform runtime guards (`GameSettingsService` WebGL `PlayerPrefs` fallback & resolution guard, `MainMenuController` WebGL quit hide, `ThirdPersonCamera` mobile look delta, `MobileTouchControlsUI` virtual stick & combat buttons) + 1-click multi-target exporter (`ZenithMultiPlatformExporter`: Windows x64 + itch.io `.zip`, Linux x64, WebGL itch.io `.zip`, Android APK, macOS Universal).

## Enemy Archetypes (`DesertEnemyController` — Strictly NO Enemy Sunburn!)

All 6 archetypes implement `IDamageable`, `IBossDamageable`, `IEnemyAttackSource`, and `IAccessoryStatusTarget`, preserve authentic character textures upgraded to URP Lit (`UpgradeCharacterMaterialToUrp`), and enforce valid Humanoid Avatars (`EnsureEnemyFbxHumanoidAvatars()`):

| Archetype | Stage | Rigged Humanoid FBX | HP / Structure | Speed | Tactical Role |
|---|---|---|---|---|---|
| **Sa Mạc Ảnh Khách** (*Dune Assassin*) | Stage 2 | `RiggedNinja.fbx` (`1.00×`) | `115 HP` / `75 TT` | `4.3 m/s` | Fast flanker: quick High/Mid jabs + Low Sweeps; baits Player into sunlight |
| **Xích Nhật Võ Sĩ** (*Sun-Scorched Duelist*) | Stage 2 | `RiggedEne2.fbx` (`1.04×`) | `175 HP` / `100 TT` | `3.3 m/s` | Disciplined brawler guarding shade chokepoints & mirror plaza |
| **Liệt Dương Hộ Pháp** (*Solar Enforcer — Elite*) | Stage 2 | `Enemy3F.fbx` (`1.15×`) | `275 HP` / `135 TT` | `2.65 m/s` | Heavy knockback **Sun-Shove Slam** (`15.5f`) shoving Player out of shade |
| **Sơn Lâm Ám Sát** (*Forest Scout*) | Stage 1 | `RiggedNinja.fbx` (`1.00×`) | `105 HP` / `70 TT` | `4.1 m/s` | Agile mountain ambush scout |
| **Sơn Tặc Kiếm Khách** (*Forest Swordsman*) | Stage 1 | `RiggedEne2.fbx` (`1.03×`) | `160 HP` / `95 TT` | `3.2 m/s` | Disciplined trail & courtyard guardian |
| **Hắc Phong Hộ Pháp** (*Forest Brute — Elite*) | Stage 1 | `Enemy3F.fbx` (`1.14×`) | `250 HP` / `130 TT` | `2.6 m/s` | Heavy Summit Altar guardian sealing the Stage 2 Expedition Portal |

## Stage 2 Tactical Encounter & 8-Chest Map (10 Camps / 26 Enemies)

| Zone | Camp / Chest | Formation & Tactical Design | Unlocked Reward / Synergy |
|---|---|---|---|
| **Zone 1** *Cổng Hẻm Nắng* | `0` enemies · `stage2_z1_gate_chest` (Unlocked) + 2 Supplies + **Return Dojo Portal** | Safe onboarding for Sun/Shade, Water Jars, and HUD | `350G`, `5` Đá I, `2` Herbal Poultice, `2` Kunai |
| **Zone 2** *Dịch Trạm Bỏ Hoang* | **Camp Z2-A** (2) · **Camp Z2-B** (3) | Teaches shooting Kunai Canopy mid-fight; Z2-B unseals hidden chest | `stage2_z2_waystation_chest` · `stage2_z2_hidden_chest` (**Locked → `tiger_beads`**) |
| **Zone 3** *Hẻm Gió Cát Liệt Nhật* | **Camp Z3-A** (2) · **Camp Z3-B** (3) + 2 Supplies | Enforcers shove Player out of arch shade during `28s` Solar Flare | `stage2_z3_canyon_chest` (**Locked → `void_sigil`**) |
| **Zone 4** *Cổ Trấn Gương Đồng* | **Camp Z4-A** (2) · **Camp Z4-B** (3) · **Camp Z4-C** (2) | Z4-B defends Bronze Sun Mirrors → `SunSealGate` vault; Z4-C guards north terrace | `stage2_z4_mirror_vault_chest` (**NEW `jade_sun_fan`**) · `stage2_z4_thunder_chest` (**Locked → `thunder_ring`**) |
| **Zone 5** *Hồ Cạn Khô* | **Camp Z5-A** (4) · **Camp Z5-B** (2) + 2 Supplies | Rotating Wind Banner Shade + 5 Water Jars (`thunder_ring` wet `5.4m` AoE) | `stage2_z5_lakebed_chest` (**Locked → `iron_gourd`**) |
| **Zone 6** *Thiên Đỉnh Đài* | **Solar Alignment Ritual (3 Mirrors + `Z6_SolarAlignmentAltar`)** · **Camp Z6-Vanguard** (3 Elites) + 2 Supplies + **Summit Boss Portal (`LavaBossArena`)** | Align **3 Bronze Mirrors** (West, East, South-East) under rotating `22m` gnomon shadow (`18 → 24 → 30°/s`), Solar Flare surge (`2/3`), & Elite Vanguard pressure to fire the Conduit Beam breaking the Boss Portal seal (NO enemy wipe required!) | **3/3 Mirrors → Unseals Boss Portal (`LavaBossArena`)**; optional **Camp Z6-Vanguard clear → `stage2_z6_summit_chest` (NEW `solar_crown_ring`** + `1.400G`, `6` Đá II, `4` Đá III) |

## Stage 1 Connected Campaign Map (8 Camps / 23 Enemies)

- Preserves Master SuFu, all existing shrines/chests, upgrades legacy `Stage1_LPW_TreeWind` foliage to URP Lit (`LPW_TextureAtlas_01.png`), refits rotated Zone 2 Tea Manor furniture `BoxCollider`s to tight local mesh space (`FixStage1RotatedManorColliders`), adds Return Portal to Dojo (Zone 1), 8 Forest Bandit camps (23 rigged Humanoid enemies), 4 supply caches, and the sealed Summit Expedition Portal → `Stage2_SunburnRidge` (unsealed by defeating Camp `S1_Z6_SummitGuardians`).

## Two New Production Sunburn Relics (8 Total Relics in `PlayerInventoryService`)

| Relic ID & Name | Dual Stats (Lv `0 → 9`) | Tier 1 Passive | Tier 2 Passive |
|---|---|---|---|
| **`jade_sun_fan`** — **QUẠT NGỌC TỊ HỎA** (*Cool Jade Fan*, Lv.2 base) | **Kháng Nắng:** `20%` (`+4%/Lv`, cap `60%`) · **Hồi Tư Thế:** `6%` (`+3%/Lv`) | **Thanh Phong Phất (Lv.2):** Parry & Avoid shed `+10` extra Sunburn (`-25` total), pause `2.2s` | **Hàn Sương Phản Chấn (Lv.6):** Parry in *Scorched Edge* unleashes `3.5m` Frost Shockwave (`25 HP + 28 TT`) |
| **`solar_crown_ring`** — **NHẬT LUÂN KHUYÊN** (*Solar Crown Ring*, Lv.3 base) | **Sát thương:** `8%` (`+3.5%/Lv`) · **Phá giáp:** `8%` (`+3.5%/Lv`) | **Liệt Dương Kình (Lv.2):** *Scorched Edge* scales `+15% → +25%` dmg and `+10% → +20%` posture break | **Thiên Đỉnh Bất Diệt (Lv.7):** *Sunburned* duration `2.5s`; exiting grants `3.0s` *Cooled* + `20 HP` heal |

## Multi-Platform Build & Export Architecture

- **Menu & CLI Exporter:** `Assets/Editor/ZenithMultiPlatformExporter.cs` (`Zenith/Export Multi-Platform/...`)
  - `ExportWindowsFromCli`: `Builds/Windows_x64/Zenith.exe` + itch.io-ready `Builds/Zenith_Windows_x64_itchio.zip` (verified `EXIT=0`)
  - `ExportWebGLFromCli`: `Builds/WebGL_itchio/` + `Builds/Zenith_WebGL_itchio.zip` (when WebGL Build Support module is installed)
  - `ExportLinuxFromCli`: `Builds/Linux_x64/Zenith.x86_64` + `Builds/Zenith_Linux_x64_itchio.zip`
  - `ExportAndroidFromCli`: `Builds/Android/Zenith.apk`
  - `ExportMacOSFromCli`: `Builds/macOS/Zenith.app`
  - `ExportAllInstalledFromCli`: Automatically detects installed Unity playback engines and builds every available target cleanly.
- **Runtime Platform Compatibility:**
  - `GameSettingsService.cs`: `PlayerPrefs` persistence on WebGL/mobile + fullscreen/resolution guard (`!UNITY_WEBGL && !UNITY_ANDROID && !UNITY_IOS`).
  - `MainMenuController.cs`: Hides desktop Quit button automatically on WebGL (`#if UNITY_WEBGL && !UNITY_EDITOR`).
  - `MobileTouchControlsUI.cs`: Auto-attaches on mobile/handheld/touch devices with left virtual joystick + right touch-drag camera + Attack/Guard/Dodge/Jump/Interact/Item/Skill buttons feeding `ThirdPersonCamera.SetExternalLookDelta` and `PlayerController`.

## Project Structure (Delta Files)

```
Assets/Scripts/Sunburn/Combat/
  DesertEnemyArchetype.cs         → 6 archetypes (3 Desert + 3 Forest) & stat presets
  DesertEnemyController.cs        → Production enemy AI (HP, Structure, Guard Break, Death, Loot drops, Leash, Overhead bar, AttackWarningSignal)
  EncounterZoneController.cs      → Anti-gank Attack Token coordinator, group alert, camp-clear LootChest & StageTransitionPortal unsealing
  WorldLootPickup.cs              → Magnetized 3D physical pickup orb/supply cache
Assets/Scripts/World/
  StageTransitionPortal.cs        → Reusable Ink & Ember multi-stage archway portal (flush 0.20m base, lock/unlock, fade load)
  ZoneBannerTrigger.cs            → Non-blocking SphereCollider trigger announcing Zone titles
Assets/Scripts/UI/HUD/
  ZoneTitleBannerUI.cs            → Calligraphic stage/zone entry banner
  PlayerDeathOverlayUI.cs         → Universal Ink & Ember death overlay for non-boss scenes
  MobileTouchControlsUI.cs        → On-screen touch controls for Android/iOS/tablet
Assets/Editor/
  ZenithEncounterBuilderUtility.cs → Guaranteed Humanoid Avatar FBX importer, URP enemy/KayKit/portal factories, FitLocalSpaceBoxCollider
  ZenithCampaignWiringSetup.cs     → 1-click full campaign wiring (Dojo ⇄ Stage 1 → Stage 2 → LavaBossArena) + Stage 1 shader & Manor collider fixes
  ZenithMultiPlatformExporter.cs   → Multi-platform exporter + itch.io zip packager
Assets/UI/Art/Accessories/
  Art_Relic_JadeSunFan.png         → 1024×1024 transparent Ink & Ember sprite
  Art_Relic_SolarCrownRing.png     → 1024×1024 transparent Ink & Ember sprite
Assets/Tests/PlayMode/
  SunburnEncountersAndLootPlayModeTests.cs → 12 PlayMode tests covering AI, tokens, drops, 2 new relics, Stage 2 live camps/portals, Dojo+Stage 1 loop, instant shade burn-stop, death collapse+UI, live 11-spot Stage 2 shade coverage, Zone 6 walkability + anti-air-step jump, enemy HP bars, 8-way grounded locomotion, AND Zone 6 3-Mirror Solar Alignment Ritual unlocking Boss Portal without killing enemies!
```

## Success Criteria

- [x] `Stage2_SunburnRidge.unity` spawns **10 camps (26 enemies)** and `Stage1_MountainForest.unity` spawns **8 camps (23 enemies)** — ALL 49 enemies carry valid Humanoid Avatars (`anim.avatar.isValid && anim.isHuman`, ZERO T-pose) and URP Lit materials (`0` magenta/`Standard` shaders).
- [x] Both new Sunburn relics (`jade_sun_fan`, `solar_crown_ring`) scale Lv `0→9`, display crisp 1024×1024 artwork across all UIs, and execute all 4 Tier 1/2 passives accurately while preserving exact `2-owned / 0-equipped` start baseline.
- [x] Full connected campaign portals (`Dojo ⇄ Stage 1 → Stage 2 → LavaBossArena`) unlock cleanly (Stage 1 Summit Portal via Summit Guardians; Stage 2 Zone 6 Boss Portal via **3-Mirror Solar Alignment Ritual** without forcing full enemy elimination, while Camp Z6-Vanguard guards the optional *Nhật Luân Khuyên* Boss Chest).
- [x] Player death outside Boss Arena collapses smoothly and opens `PlayerDeathOverlayUI`; jumping zeroes airborne `stepOffset` and never steps on invisible air; Zone 6 *Thiên Đỉnh Đài* walks smoothly from 360° with zero invisible walls; all 11 live Stage 2 shade spots halt HP burn immediately.
- [x] Overhead enemy HP + delayed gold damage trail + Structure micro-bars AND top-center `ZenithGameplayHUD` enemy HP + Structure bars carry valid Sprites and visibly shrink on every single hit; enemies use 8-way 2D `CombatLocomotion` with displacement-driven stride cadence matching (zero sliding).
- [x] **12/12** `SunburnEncountersAndLootPlayModeTests`, **6/6** `Stage2SunburnWorldEditModeTests`, **109/109** total PlayMode tests, **22/22** URP Visual Captures, and standalone Windows x64 + itch.io `.zip` export ALL pass.

## Boundaries

- **Always:**
  - Keep Sunburn strictly **player-only** — never attach `PlayerSunburnController` or `SunExposureSensor` to any enemy.
  - Keep `EnsureEnemyFbxHumanoidAvatars()` before spawning enemies so `RiggedEne2.fbx` / `RiggedNinja.fbx` / `Enemy3F.fbx` NEVER regress to T-pose.
  - Keep baseline `OwnedAccessoryCount == 2`, `EquippedCount == 0`, `ConsumableSlotCount == 4`, `HasAnyBonus == false`.
- **Never:**
  - Modify `Packages/manifest.json` or break `BossArenaPortalInteractable` / Dojo chests / existing 84 baseline tests.
  - Use plain prototype text for world loot pickups or combat VFX.
