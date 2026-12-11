# Task Breakdown: Sunburn Initiative & Full Campaign (V1)

## Module 1: `sunburn-core`

- [x] Task 1.1: Implement `SunburnTypes.cs`, `SunExposureSensor.cs`, and `PlayerSunburnController.cs`
  - Acceptance: Player-only `0–100` gauge, feet-anchored 4-ray DirectionalLight sensor (`0.025s` cadence, `420m` canyon range, ignores player & triggers), 3 tiers (`Stable`, `ScorchedEdge`, `Sunburned`), Parry/Avoid `-15` + `1.5s` pause, passive Block in sun `+8`, non-lethal `4 HP/s` burn strictly while exposed (`>= 1 HP` floor), instant burn-stop & cool-steam on shade entry, 4-layer soft-radial VFX, clean provider API & events.
  - Verify: `SunburnCorePlayModeTests` 7/7 + live Stage 2 shade tests passed.
  - Files: `Assets/Scripts/Sunburn/SunburnTypes.cs`, `Assets/Scripts/Sunburn/SunExposureSensor.cs`, `Assets/Scripts/Sunburn/PlayerSunburnController.cs`, `Assets/Scripts/Combat/PlayerHealth.cs`

- [x] Task 1.2: Wire opt-in hooks into `PlayerController`, `ZenithGameplayHUD`, and `LocalizationService`
  - Acceptance: `PlayerController` applies Sunburn multipliers & Parry/Avoid/Block/Item callbacks ONLY when active (`1.0×` baseline otherwise); `ZenithGameplayHUD` renders thin Ink & Ember Sunburn bar, status badges, Solar Flare micro-banner, and edge-only procedural heat vignette (immediately clearing in shade) with full VI/EN keys.
  - Verify: `SunburnCorePlayModeTests` + all 84 legacy PlayMode tests passed.
  - Files: `Assets/Scripts/Player/PlayerController.cs`, `Assets/Scripts/UI/HUD/ZenithGameplayHUD.cs`, `Assets/Scripts/UI/Settings/LocalizationService.cs`

- [x] Task 1.3: Write and run `SunburnCorePlayModeTests.cs`
  - Acceptance: All 7 core unit/PlayMode assertions pass with zero baseline drift.
  - Verify: Unity CLI PlayMode passed 7/7.
  - Files: `Assets/Tests/PlayMode/SunburnCorePlayModeTests.cs`

## Module 2: `sunburn-env-mechanics`

- [x] Task 2.1: Implement `SolarFlareController.cs`, `SunShadeCanopy.cs`, `CanopyRopeAnchor.cs`, and `SundialGnomonRotator.cs`
  - Acceptance: Multi-player-safe `28s` Solar Flare cycle (`19s` calm → `3s` telegraph → `6s` `×2.5` exposure); rolled-up `SunShadeCanopy` + `CanopyRopeAnchor` (`IDamageable`) unfurling solid shade canopy on Kunai/melee strike; rotating `SundialGnomonRotator` casting real shade tracked by `SunExposureSensor`.
  - Verify: `SunburnEnvMechanicsPlayModeTests` passed.
  - Files: `Assets/Scripts/Sunburn/Env/SolarFlareController.cs`, `Assets/Scripts/Sunburn/Env/SunShadeCanopy.cs`, `Assets/Scripts/Sunburn/Env/CanopyRopeAnchor.cs`, `Assets/Scripts/Sunburn/Env/SundialGnomonRotator.cs`

- [x] Task 2.2: Implement `WaterJarInteractable.cs`, `CooledPuddle.cs`, `BronzeSunMirror.cs`, `SunSealGate.cs`, and wet Thunder Ring synergy
  - Acceptance: Breakable `WaterJarInteractable` (`IDamageable`) spawns multi-player-safe `8s` `CooledPuddle` (`-50` Sunburn + `4s` Cooled + Thunder Ring Tier 2 radius boost `3.2m → 5.4m`); `[E]`-rotatable `BronzeSunMirror` unlocks `SunSealGate` after `1.2s` beam charge.
  - Verify: `SunburnEnvMechanicsPlayModeTests` passed 5/5.
  - Files: `Assets/Scripts/Sunburn/Env/WaterJarInteractable.cs`, `Assets/Scripts/Sunburn/Env/CooledPuddle.cs`, `Assets/Scripts/Sunburn/Env/BronzeSunMirror.cs`, `Assets/Scripts/Sunburn/Env/SunSealGate.cs`, `Assets/Scripts/Player/PlayerController.cs`

- [x] Task 2.3: Write and run `SunburnEnvMechanicsPlayModeTests.cs`
  - Acceptance: All 5 environmental systems pass end-to-end PlayMode tests including real `ThrowingKunaiProjectile` impacts.
  - Verify: Unity CLI PlayMode passed 5/5.
  - Files: `Assets/Tests/PlayMode/SunburnEnvMechanicsPlayModeTests.cs`

## Module 3: `sunburn-world-map` (`scenario-unity-world-building`)

- [x] Task 3.1: Implement `Stage2TerrainRecipe.cs`, `Stage2ZoneManifest.cs`, and `Stage2AmbientDesertFX.cs`
  - Acceptance: Pure deterministic `1025×1025` heightmap generator (`seed = 202602`, `Hash = 0xB955AFE0AEF7F102`) with 6 desert-canyon basins, thermal erosion, slope-aware A* paths (`MaxRoadGrade = 9.76% <= 10%`), 4-layer splat maps, and `360°` perimeter canyon rim (`>= 38m`).
  - Verify: `Stage2SunburnWorldEditModeTests` Gates 1, 2, 5 passed.
  - Files: `Assets/Scripts/Sunburn/World/Stage2TerrainRecipe.cs`, `Assets/Scripts/Sunburn/World/Stage2ZoneManifest.cs`, `Assets/Scripts/Sunburn/World/Stage2AmbientDesertFX.cs`

- [x] Task 3.2: Implement `Stage2SunburnWorldBuilder.cs` and generate `Stage2_SunburnGym.unity` & `Stage2_SunburnRidge.unity`
  - Acceptance: Deterministic builder generates Level Gym + `520m × 520m` 6-zone **Xích Nhật Cốc** (`TerrainData` persisted BEFORE `SetAlphamaps`, `heightmapPixelError = 2`, `Detail Patch = 16`, 4 desert layers, 3 URP-lit Sandy rock variants with convex `MeshCollider`s, KayKit columns with local-space `BoxCollider`s, flush `0.24m` pavilion plinths + 4 perimeter ramps, flat `MeshCollider` Zone 6 Sundial Dais + 8 beveled `14°` approach ramps, 10 live camps, 8 chests, 6 supplies, 2 portals).
  - Verify: Unity CLI `-executeMethod ZenithCampaignWiringSetup.WireAllFromCli` exited 0 with zero errors.
  - Files: `Assets/Editor/Stage2SunburnWorldBuilder.cs`, `Assets/Scenes/Stage2_SunburnGym.unity`, `Assets/Scenes/Stage2_SunburnRidge.unity`, `Assets/Materials/Stage2/*`

- [x] Task 3.3: Write and run EditMode & PlayMode World Audits + Visual URP Contact Sheets
  - Acceptance: `Stage2SunburnWorldEditModeTests` (**6/6 PASS** including Gate 6 Anti-Dome & 5-scene Collider Fidelity), `Stage2SunburnMapPlayModeTests` (**1/1 PASS**), and `Stage2SunburnVisualAudit` (**22/22 PASS**, `0.00%` magenta, `0` missing scripts, `0` error/Standard shaders).
  - Verify: XML reports + `Docs/Stage2_Sunburn_World_Audit.md` + visual inspection of PNG captures.
  - Files: `Assets/Tests/EditMode/Stage2SunburnWorldEditModeTests.cs`, `Assets/Tests/PlayMode/Stage2SunburnMapPlayModeTests.cs`, `Assets/Editor/Stage2SunburnVisualAudit.cs`, `Assets/Editor/ZenithColliderAndShadeAudit.cs`

## Module 4: `sunburn-encounters-and-loot` & Full Connected Campaign

- [x] Task 4.1: Generate Ink & Ember relic artwork (`Art_Relic_JadeSunFan.png`, `Art_Relic_SolarCrownRing.png`) and implement 8-relic economy + 4 live Sunburn passives
  - Acceptance: Transparent 1024×1024 PNG sprites wired across `PlayerInventoryService` (exact 2-owned/0-equipped baseline preserved), `PlayerSunburnController`, `InventoryPanelUI`, `AccessoryUpgradeUI`, `ZenithGameplayHUD`, and `LocalizationService` (VI/EN).
  - Verify: `SunburnEncountersAndLootPlayModeTests.TwoNewSunburnRelics_UnlockScaleAndExecuteAllFourSunburnPassives` passed.
  - Files: `Assets/UI/Art/Accessories/Art_Relic_JadeSunFan.png`, `Assets/UI/Art/Accessories/Art_Relic_SolarCrownRing.png`, `Assets/Scripts/Inventory/PlayerInventoryService.cs`, `Assets/Scripts/Sunburn/PlayerSunburnController.cs`, `Assets/Scripts/UI/Inventory/InventoryPanelUI.cs`, `Assets/Scripts/NPC/AccessoryUpgradeUI.cs`

- [x] Task 4.2: Build real enemy AI (`DesertEnemyController`), anti-gank `EncounterZoneController`, `WorldLootPickup`, `StageTransitionPortal`, and `ZoneTitleBannerUI`
  - Acceptance: 6 rigged Humanoid archetypes (strictly NO enemy Sunburn), Attack Token pool (`max 1–2`, `0.75s` stagger), camp-clear chest & portal unsealing, magnetized 3D world loot orbs, calligraphic stage/zone banners.
  - Verify: `SunburnEncountersAndLootPlayModeTests` passed.
  - Files: `Assets/Scripts/Sunburn/Combat/DesertEnemyArchetype.cs`, `Assets/Scripts/Sunburn/Combat/DesertEnemyController.cs`, `Assets/Scripts/Sunburn/Combat/EncounterZoneController.cs`, `Assets/Scripts/Sunburn/Combat/WorldLootPickup.cs`, `Assets/Scripts/World/StageTransitionPortal.cs`, `Assets/Scripts/UI/HUD/ZoneTitleBannerUI.cs`, `Assets/Scripts/World/ZoneBannerTrigger.cs`

- [x] Task 4.3: Wire full connected campaign (`MainMenu → Dojo ⇄ Stage 1 → Stage 2 → LavaBossArena`)
  - Acceptance: Dojo wired with West Stage 1 & East Stage 2 Expedition Portals (preserving Boss Portal & 4 chests); Stage 1 wired with 8 Forest camps (23 enemies), Return & Stage 2 Summit Portals, LPW foliage URP fix, and refitted Zone 2 Tea Manor colliders; Stage 2 wired with 10 Desert camps (26 enemies), 8 chests, 6 supplies, and Return & Lava Boss Summit Portals.
  - Verify: `ZenithCampaignWiringSetup.WireAllFromCli` + PlayMode full campaign loop test passed.
  - Files: `Assets/Editor/ZenithEncounterBuilderUtility.cs`, `Assets/Editor/ZenithCampaignWiringSetup.cs`, `Assets/Editor/Stage1Zone2ManorSetup.cs`

## Module 5: Playtest Hardening, Shade/Collider/Jump Fixes & Multi-Platform Export

- [x] Task 5.1: Fix Enemy T-Pose, Player Death Freeze & Universal Death UI, and Sunburn VFX Overhaul
  - Acceptance: All 3 enemy FBXs (`RiggedNinja.fbx`, `RiggedEne2.fbx`, `Enemy3F.fbx`) enforced Humanoid with valid Avatars; Player collapses cleanly on death and triggers `PlayerDeathOverlayUI` outside `LavaBossArena`; 4-layer procedural soft-radial Sunburn VFX + edge-only vignette replace blocky square particles.
  - Verify: `SunburnEncountersAndLootPlayModeTests` (`PlayerDeath_OutsideBossArena_CollapsesPlayerAndShowsDeathOverlayUI` + Humanoid Avatar assertions on all 49 enemies) passed.
  - Files: `Assets/Editor/ZenithEncounterBuilderUtility.cs`, `Assets/Scripts/Player/PlayerController.cs`, `Assets/Scripts/UI/HUD/PlayerDeathOverlayUI.cs`, `Assets/Scripts/Sunburn/PlayerSunburnController.cs`, `Assets/Scripts/UI/HUD/ZenithGameplayHUD.cs`

- [x] Task 5.2: Fix Shade Burn Bug, Zone 6 *Thiên Đỉnh Đài* Blocking Domes, and Jump Air-Stepping
  - Acceptance:
    - `SunExposureSensor` anchored to `CharacterController.bounds.min.y` (fixes `2.15m` over-head ray bug), 4-ray sun+overhead coverage, `420m` canyon range, `0.025s` cadence; `PlayerSunburnController` immediately stops HP burn & extinguishes heat VFX in shade; `SandyRock` boulders & KayKit columns carry tight shade colliders.
    - `SundialOuterDisc_52m` & `SundialBronzeDial_26m` `CapsuleCollider` spheres (`52m`/`26m` invisible domes!) replaced with exact flat convex `MeshCollider`s + 8 wide `14°` perimeter approach ramps; Zone 2/4 Pavilion plinths lowered to `0.24m` + 4 perimeter ramps; Portal bases lowered to `0.20m`; Stage 1 rotated Tea Manor furniture `BoxCollider`s refitted via `FitLocalSpaceBoxCollider`.
    - `PlayerController` zeroes `CharacterController.stepOffset` while airborne, kills upward velocity on `CollisionFlags.Above`, and uses `-3.5 m/s` grounded slope snap.
  - Verify: `ZenithColliderAndShadeAudit` (`0` oversized colliders in all 5 scenes), EditMode Gate 6 (`6/6`), PlayMode live 11-spot Stage 2 shade test + live Zone 6 walkability & anti-air-step jump test (`106/106` total).
  - Files: `Assets/Scripts/Sunburn/SunExposureSensor.cs`, `Assets/Scripts/Sunburn/PlayerSunburnController.cs`, `Assets/Scripts/Player/PlayerController.cs`, `Assets/Editor/Stage2SunburnWorldBuilder.cs`, `Assets/Editor/ZenithEncounterBuilderUtility.cs`, `Assets/Editor/ZenithCampaignWiringSetup.cs`, `Assets/Editor/Stage1Zone2ManorSetup.cs`, `Assets/Scripts/World/StageTransitionPortal.cs`, `Assets/Editor/ZenithColliderAndShadeAudit.cs`

- [x] Task 5.3: Fix Enemy HP Bar Rendering, Stop Enemy Movement Sliding, and Redesign Zone 6 (*Thiên Đỉnh Đài*) Imperial Solar Sanctuary
  - Acceptance:
    - Overhead enemy HP + delayed gold damage trail + Structure bars (`DesertEnemyController`) and top-center `ZenithGameplayHUD` enemy HP + Structure bars carry valid `Sprite`s (`Image.Type.Filled`) and shrink immediately on every hit (including without hard MMB Lock-On via `LastDamagedEnemy`).
    - `EnemyAnimator.controller` upgraded via `UpgradeEnemyAnimatorLocomotion()` with 8-way 2D `CombatLocomotion` (`Fight_Idle`, 8-way `HumanM@Walk01_*`, 4-way `HumanM@Run01_*`); `DesertEnemyController` drives `(MoveX, MoveZ)` + stride-matched `animator.speed` from actual post-`Move` ground displacement with smooth acceleration & `-3.5 m/s` slope snap (zero ice-skating!).
    - Zone 6 (*Thiên Đỉnh Đài*) redesigned with textured PBR `Stage2_AltarCourtFloor.mat`, glowing volcanic-bronze `Stage2_AltarInnerDial.mat`, `Stage2_ImperialGold.mat`, concentric gold/terracotta rings, 12 golden sun-rays, sculpted 3-tier `30m` Solar Stele + Double Armillary Crown + glowing core orb, 4 corner Wuxia Solar Brazier Sanctuary Towers with warm PointLights, 4 outer ruined monoliths, and framed cardinal approach stairways.
  - Verify: EditMode **6/6** (including Zone 6 textured `_BaseMap` & anti-dome collider check), PlayMode **108/108** (`EnemyHpBars_HaveValidSpritesAndShrinkImmediatelyOnHit_OverheadAndTopHud` + `EnemyAnimatorAndMovement_Uses8WayCombatLocomotionAndMatchesGroundVelocity`), Visual Audit **22/22** (`F_Zone6Sundial_fogOn.png` & `s2_z6_vanguard_portal.png` visually inspected).
  - Files: `Assets/Scripts/Sunburn/Combat/DesertEnemyController.cs`, `Assets/Scripts/UI/HUD/ZenithGameplayHUD.cs`, `Assets/Editor/ZenithEncounterBuilderUtility.cs`, `Assets/Scripts/Sunburn/Env/SundialGnomonRotator.cs`, `Assets/Editor/Stage2SunburnWorldBuilder.cs`, `Assets/Animators/EnemyAnimator.controller`

- [x] Task 5.4: Implement Zone 6 Summit Progression Mechanism (*Hội Tụ 3 Gương Nhật Quỹ* — Solar Alignment Ritual)
  - Acceptance:
    - Created `SolarAlignmentAltar.cs` at the base of Zone 6's `Z6_ZenithSundialObelisk` with trigger receptor sphere, 3 glowing receptor orbs + inlaid golden floor sightline channels pointing to 3 rotatable `BronzeSunMirror`s (West `(-17.5, 170)`, East `(+17.5, 170)`, South-East `(+11.31, 158.69)`).
    - Upgraded `BronzeSunMirror.cs` with Ink & Ember world-space `[E] Xoay gương đồng` prompt, `SolarAlignmentAltar` beam convergence, ritual lock state, and raycast filtering ignoring `ZoneBannerTrigger`/enemy/player capsules.
    - Escalates `SundialGnomonRotator` rotation speed (`18 → 24 → 30°/s`) and triggers `SolarFlareController.TriggerEscalationSurge(2.5f)` at `2/3` mirrors; at `3/3` mirrors ignites a golden Portal Conduit Beam north into `Portal_S2_ToLavaBossArena` and unlocks the Boss Portal immediately without requiring enemy elimination (Camp Z6-Vanguard remains linked to optional *Nhật Luân Khuyên* Boss Chest).
  - Verify: EditMode **6/6**, PlayMode **109/109** (`Stage2Live_Zone6SolarAlignmentRitual_Aligning3MirrorsEscalatesSundialAndUnlocksBossPortalWithoutKillingEnemies`), Visual Audit **22/22** (`F_Zone6Sundial_fogOn.png` & `s2_z6_vanguard_portal.png` visually inspected).
  - Files: `Assets/Scripts/Sunburn/Env/SolarAlignmentAltar.cs`, `Assets/Scripts/Sunburn/Env/BronzeSunMirror.cs`, `Assets/Scripts/Sunburn/Env/SundialGnomonRotator.cs`, `Assets/Scripts/Sunburn/Env/SolarFlareController.cs`, `Assets/Scripts/UI/Settings/LocalizationService.cs`, `Assets/Editor/Stage2SunburnWorldBuilder.cs`, `Assets/Tests/PlayMode/SunburnEncountersAndLootPlayModeTests.cs`

- [x] Task 5.5: Implement Multi-Platform Compatibility & 1-Click Multi-Target Exporter (`Windows / Linux / WebGL / Android / macOS`)
  - Acceptance: WebGL/Mobile-safe `GameSettingsService` & `MainMenuController`, `MobileTouchControlsUI` + `ThirdPersonCamera.SetExternalLookDelta`, and `ZenithMultiPlatformExporter.cs` producing ready-to-play standalone + itch.io `.zip` builds.
  - Verify: `ZenithMultiPlatformExporter.ExportWindowsFromCli` produces `Builds/Windows_x64/Zenith.exe` & `Builds/Zenith_Windows_x64_itchio.zip` with `EXIT=0` after all fixes are baked in.
  - Files: `Assets/Scripts/UI/Settings/GameSettingsService.cs`, `Assets/Scripts/UI/MainMenu/MainMenuController.cs`, `Assets/Scripts/Camera/ThirdPersonCamera.cs`, `Assets/Scripts/UI/HUD/MobileTouchControlsUI.cs`, `Assets/Editor/ZenithMultiPlatformExporter.cs`
