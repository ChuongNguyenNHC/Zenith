# Implementation Plan: Sunburn Initiative & Full Campaign (V1)

> **Status:** All 5 slices (Core, Env Mechanics, Stage 2 World Map, Full Campaign Encounters & Loot, and Playtest Hardening + Zone 6 3-Mirror Solar Alignment Ritual / Enemy HP Bars / 8-Way Grounded Locomotion / Zone 6 Solar Sanctuary Redesign / Collider-Shade-Jump Fixes / Multi-Platform Export) implemented and verified (**6/6 EditMode**, **109/109 PlayMode**, **22/22 Visual URP Captures**, **Windows x64 + itch.io `.zip` Export Verified**).

Grounded in:
- [spec/capability-map.md](../spec/capability-map.md)
- [spec/SPEC-sunburn-core.md](../spec/SPEC-sunburn-core.md)
- [spec/SPEC-sunburn-env-mechanics.md](../spec/SPEC-sunburn-env-mechanics.md)
- [spec/SPEC-sunburn-world-map.md](../spec/SPEC-sunburn-world-map.md)
- [spec/SPEC-sunburn-encounters-and-loot.md](../spec/SPEC-sunburn-encounters-and-loot.md)

## Component Architecture & Dependency Flow

```
[Slice 1: sunburn-core]
  SunburnTypes + SunExposureSensor (feet-anchored 4-ray, 40Hz, 420m) + PlayerSunburnController (4-layer soft-radial VFX)
    ├── PlayerHealth (ApplyHeatBurnDamage, OnDied)
    ├── PlayerController (Sunburn hooks, death collapse, airborne stepOffset=0, CollisionFlags.Above clamp, -3.5m/s slope snap)
    ├── LocalizationService (VI/EN Sunburn, Relics, Portals, Death UI)
    ├── ZenithGameplayHUD (Sunburn gauge, badges, flare banner, edge-only vignette clearing immediately in shade)
    └── PlayerDeathOverlayUI (universal non-boss death screen: Retry / Dojo / Main Menu)
         │
         ▼
[Slice 2: sunburn-env-mechanics]
  SolarFlareController (28s cycle, multi-player safe)
  SunShadeCanopy + CanopyRopeAnchor (IDamageable -> Kunai/melee unfurls solid shade canopy)
  WaterJarInteractable + CooledPuddle (IDamageable, multi-player safe -> -50 Sunburn, 4s Cooled, Thunder Ring 3.2m -> 5.4m)
  BronzeSunMirror + SunSealGate ([E] rotate + Ink & Ember prompt -> sunbeam unlocks Zone 4 treasure vault)
  SolarAlignmentAltar (Zone 6 Summit 3-Mirror Solar Alignment Ritual: escalates gnomon 18->24->30 deg/s + Solar Flare surge + North Conduit Beam unlocking LavaBossArena portal)
  SundialGnomonRotator (Zone 5 Wind Tower & Zone 6 rotating directional shadow casters with live speed escalation)
         │
         ▼
[Slice 3: sunburn-world-map (scenario-unity-world-building)]
  Stage2TerrainRecipe (deterministic 1025x1025 heightmap, erosion, A* roads <= 10%, 4-layer splat, audit math)
  Stage2ZoneManifest (locked metrics, 6 desert-canyon zones, bookmarks, anchors)
  Stage2AmbientDesertFX + Stage2SunburnWorldBuilder (flat MeshCollider Sundial Dais + 8 approach ramps + boulder/column shade colliders)
  Stage2SunburnVisualAudit (22 URP captures) + ZenithColliderAndShadeAudit (5-scene PhysX & shade diagnostic)
         │
         ▼
[Slice 4 & 5: sunburn-encounters-and-loot + Hardening & Multi-Platform Export]
  ZenithEncounterBuilderUtility (guaranteed Humanoid Avatar FBX import, URP enemy/KayKit/portal factories, FitLocalSpaceBoxCollider)
  DesertEnemyController (6 archetypes, NO enemy Sunburn) + EncounterZoneController (Attack Tokens, chest/portal unseal)
  WorldLootPickup + StageTransitionPortal + ZoneTitleBannerUI + ZoneBannerTrigger
  ZenithCampaignWiringSetup (Dojo ⇄ Stage 1 → Stage 2 → LavaBossArena + Stage 1 LPW shader & rotated Manor collider fix)
  MobileTouchControlsUI + WebGL/Mobile Settings Guards + ZenithMultiPlatformExporter (Win64 / Linux64 / WebGL / Android / macOS + itch.io .zip)
```

## Implementation Order & Verification Checkpoints (Verified Results)

1. **Slice 1 — `sunburn-core`:** ✅ Complete
   - Implemented `SunburnTypes.cs`, `SunExposureSensor.cs`, `PlayerSunburnController.cs`, and minimal opt-in hooks across `PlayerHealth`, `PlayerController`, `LocalizationService`, and `ZenithGameplayHUD`.
   - **Checkpoint 1:** `SunburnCorePlayModeTests` **7/7 PASS**, existing Dojo baseline verified `1.0×`.

2. **Slice 2 — `sunburn-env-mechanics`:** ✅ Complete
   - Implemented `SolarFlareController.cs`, `SunShadeCanopy.cs`, `CanopyRopeAnchor.cs`, `WaterJarInteractable.cs`, `CooledPuddle.cs`, `BronzeSunMirror.cs`, `SunSealGate.cs`, and `SundialGnomonRotator.cs`.
   - **Checkpoint 2:** `SunburnEnvMechanicsPlayModeTests` **5/5 PASS**.

3. **Slice 3 — `sunburn-world-map` (`scenario-unity-world-building`):** ✅ Complete
   - Implemented `Stage2TerrainRecipe.cs`, `Stage2ZoneManifest.cs`, `Stage2AmbientDesertFX.cs`, `Stage2SunburnWorldBuilder.cs`, and `Stage2SunburnVisualAudit.cs`.
   - Generated `Stage2_SunburnGym.unity` & `Stage2_SunburnRidge.unity` (`Seed = 202602`, `HeightHash = 0xB955AFE0AEF7F102`, `MaxRoadGrade = 9.76%`).
   - **Checkpoint 3:** `Stage2SunburnWorldEditModeTests` **5/5 PASS**, `Stage2SunburnMapPlayModeTests` **1/1 PASS**.

4. **Slice 4 — `sunburn-encounters-and-loot` & Connected Multi-Stage Campaign:** ✅ Complete
   - Generated transparent 1024×1024 Ink & Ember relic artworks (`Art_Relic_JadeSunFan.png`, `Art_Relic_SolarCrownRing.png`) and expanded `PlayerInventoryService` (6 → 8 relics, preserving 2-owned / 0-equipped baseline) with 4 live Sunburn passives.
   - Built `DesertEnemyController`, `EncounterZoneController`, `WorldLootPickup`, `StageTransitionPortal`, `ZoneTitleBannerUI`, `ZoneBannerTrigger`, `ZenithEncounterBuilderUtility`, and `ZenithCampaignWiringSetup` connecting `MainMenu → ZenithUnity ⇄ Stage1_MountainForest (8 camps / 23 enemies) → Stage2_SunburnRidge (10 camps / 26 enemies, 8 chests, 6 supply caches) → LavaBossArena`.
   - **Checkpoint 4:** `102/102` PlayMode PASS, `22/22` Visual URP Captures PASS.

5. **Slice 5 — Playtest Bug Fixes, Collider/Shade/Jump Hardening & Multi-Platform Export:** ✅ Complete
   - **Enemy T-Pose Fix:** Enforced `ModelImporterAnimationType.Human` + `CreateFromThisModel` via `ZenithEncounterBuilderUtility.EnsureEnemyFbxHumanoidAvatars()` across `RiggedNinja.fbx`, `RiggedEne2.fbx`, and `Enemy3F.fbx`; verified `anim.avatar.isValid && anim.isHuman` on all 49 Stage 1 + Stage 2 enemies.
   - **Player Death Collapse & Universal Death Screen:** Added `HandlePlayerDied` / `UpdatePlayerDeathCollapse` in `PlayerController.cs` + auto-attached Ink & Ember `PlayerDeathOverlayUI.cs` (*Retry / Dojo Hub / Main Menu*) for non-boss scenes.
   - **Sunburn VFX & Instant Shade Burn-Stop Overhaul:** Replaced blocky square particles with 4-layer procedural soft-radial Gaussian embers, wispy thermal shimmer, warm rim PointLight, jade cool-steam burst, and edge-only procedural HUD vignette; upgraded `SunExposureSensor` to feet-anchored (`CharacterController.bounds.min.y`) 4-ray sampling (`0.025s`, `420m`: feet/ground-shadow + waist + chest + overhead shelter); added solid shade colliders to all `SandyRock` boulders & KayKit columns; halted HP burn & heat VFX immediately on shade entry.
   - **Thiên Đỉnh Đài Blocker & Anti-Air-Step Jump Fix:** Replaced `SundialOuterDisc_52m` and `SundialBronzeDial_26m` giant spherical `CapsuleCollider`s (`52m`/`26m` invisible domes!) with flat convex `MeshCollider`s + 8 wide `14°` sandstone perimeter ramps; lowered Zone 2/4 Pavilion plinths (`0.44m → 0.24m`) with 4 beveled ramps and Portal bases (`0.28m → 0.20m`); refitted 11 rotated Stage 1 Tea Manor furniture `BoxCollider`s via `FitLocalSpaceBoxCollider`; lowered Stage 2 Terrain `heightmapPixelError` (`4 → 2`); hardened `PlayerController` jump physics (zero `stepOffset` while airborne, kill upward velocity on `CollisionFlags.Above`, `-3.5 m/s` grounded slope snap).
   - **Enemy HP Bar & Top HUD Fix:** Assigned procedural white `Sprite` to every `Image.Type.Filled` bar in `DesertEnemyController` (overhead HP + delayed gold damage trail + Structure) and `ZenithGameplayHUD` (added dedicated top-center enemy HP + delayed gold damage trail above enemy Structure bar + tracked `LastDamagedEnemy` for `4.5s` + guaranteed sprite fallback on all HUD/buff bars) so HP bars shrink visibly on every single hit.
   - **Anti-Sliding 8-Way Enemy Locomotion:** Upgraded `EnemyAnimator.controller` via `ZenithEncounterBuilderUtility.UpgradeEnemyAnimatorLocomotion()` with 2D Freeform Directional `CombatLocomotion` (`Fight_Idle` + 8-way `HumanM@Walk01_*` + 4-way `HumanM@Run01_*`) and 1D Idle/Walk/Run; upgraded `DesertEnemyController` with smooth acceleration, real post-`Move` displacement velocity transformed to local `(MoveX, MoveZ)`, stride-matched `animator.speed`, and `-3.5 m/s` grounded slope snap.
   - **Zone 6 (*Thiên Đỉnh Đài*) Imperial Solar Sanctuary Redesign:** Upgraded flat untextured gray/beige blocks to richly textured URP PBR stone (`Stage2_AltarCourtFloor.mat`), scorched volcanic-bronze solar-ember dial (`Stage2_AltarInnerDial.mat`), burnished `Stage2_ImperialGold.mat`, concentric gold/terracotta sacred rings, 12 golden sun-rays & rune plinths, sculpted 3-tier `30m` stele with 5 gold collar bands & Double Armillary Solar Crown + glowing core orb, 4 corner Wuxia Solar Brazier Sanctuary Towers with warm amber PointLights, 4 outer ruined stone monoliths, and framed cardinal approach stairways.
   - **Zone 6 Summit Progression Ritual (*Hội Tụ 3 Gương Nhật Quỹ*):** Replaced kill-all enemy gate on `Portal_S2_ToLavaBossArena` with interactive `SolarAlignmentAltar` + 3 rotatable `BronzeSunMirror`s (West, East, South-East, clear of approach corridor, towers & water jars) featuring sleek Ink & Ember `[E] Xoay gương đồng` world prompts, 3 glowing Obelisk receptor orbs + inlaid golden floor sightline channels, dynamic encounter escalation (`1/3`: gnomon `18 → 24°/s`; `2/3`: gnomon `24 → 30°/s` + `SolarFlareController.TriggerEscalationSurge`; `3/3`: golden Conduit Beam igniting north into `Portal_S2_ToLavaBossArena` and unsealing it immediately even with all 3 Vanguard elites alive, while Camp Z6-Vanguard still unlocks the optional *Nhật Luân Khuyên* Boss Chest).
   - **Multi-Platform Compatibility & Export Pipeline:** Added `MobileTouchControlsUI`, `ThirdPersonCamera.SetExternalLookDelta`, WebGL/Mobile guards in `GameSettingsService` & `MainMenuController`, and `ZenithMultiPlatformExporter.cs` (`Windows x64`, `Linux x64`, `WebGL itch.io`, `Android APK`, `macOS`).
   - **Checkpoint 5 (Final Ship Gate):** `ZenithColliderAndShadeAudit` (`0` oversized/invisible colliders in Stage 2, Gym, Dojo, Boss Arena, and Stage 1 Manor), EditMode **6/6 PASS**, Full PlayMode **109/109 PASS**, Visual Audit **22/22 PASS**, and refreshed standalone `Builds/Windows_x64/Zenith.exe` + `Builds/Zenith_Windows_x64_itchio.zip` verified `EXIT=0`.

## Risks, Discoveries & Mitigations (As Shipped)

| Risk / Discovery | Mitigation Applied |
|---|---|
| `PrimitiveType.Cylinder` flattened into wide `52m`/`26m` Sundial discs leaves giant spherical `CapsuleCollider` domes (`+26.3m` into the sky) blocking Zone 6 & causing mid-air stepping | Replaced with exact flat convex `MeshCollider`s + 8 beveled `14°` approach ramps; locked permanently via EditMode **Gate 6** + live PlayMode Zone 6 walkability & jump test. |
| Waist-centered Player rig (`CC.center.y = 0.05, h = 2.0`) pushed `transform.position + 1.20m` Sunburn ray to `2.15m` above ground (over head!), causing burning inside real ground shadows | Anchored `SunExposureSensor` directly to `CharacterController.bounds.min.y` with 4-ray probes (`+0.22m` ground-shadow, `+0.90m` waist, `+1.35m` chest, `Vector3.up` `10.5m`), `420m` canyon range, `0.025s` cadence, plus boulder/column colliders & instant shade burn/VFX shutoff. |
| Active PhysX `CharacterController.stepOffset = 0.30m` during jump & unchecked `CollisionFlags.Above` causing air-stepping / roof-hovering | Zeroed `stepOffset` while airborne (`groundedStable ? baseStepOffset : 0f`), clamped `verticalVelocity = 0` on `CollisionFlags.Above`, increased slope snap to `-3.5 m/s`. |
| `RiggedEne2.fbx` imported without Humanoid Avatar causing T-pose enemies | Added `ZenithEncounterBuilderUtility.EnsureEnemyFbxHumanoidAvatars()` + PlayMode assertion `anim.avatar.isValid && anim.isHuman` on all 49 campaign enemies. |
| Player freezing upright in `Hit_F` on death outside `LavaBossArena` with no Death UI | Added procedural collapse in `PlayerController` + universal Ink & Ember `PlayerDeathOverlayUI` for all non-boss stages. |
| Rotated Stage 1 Tea Manor furniture `BoxCollider`s swapping local X/Z axes | Replaced world-AABB collider fitting with `ZenithEncounterBuilderUtility.FitLocalSpaceBoxCollider` in `Stage1Zone2ManorSetup` & `ZenithCampaignWiringSetup`. |
| `TerrainData` alphamaps wiped on fresh reload (`world.splat_lost`) | Created & saved `TerrainData` asset BEFORE `SetAlphamaps`; enforced by EditMode Gate 2b. |
| `SandyRock` / `Stage1_LPW_TreeWind` broken shaders in URP | Persisted URP Lit replacements (`Stage2_SandyRock.mat`, `Campaign_Stage1LpwUrp.mat`); enforced `0` error/Standard shaders in EditMode Gate 4 & Visual Audit. |
| `Image.Type.Filled` on procedural UGUI bars with `sprite == null` rendered stuck at 100% (enemy overhead HP/Structure & buff bars never shrunk) | Assigned shared procedural white `Sprite` to every `Image.Type.Filled` bar in `DesertEnemyController` & `ZenithGameplayHUD` + added top-center enemy HP + delayed gold trail bar; locked via `EnemyHpBars_HaveValidSpritesAndShrinkImmediatelyOnHit_OverheadAndTopHud`. |
| Enemies sliding/ice-skating due to 1D `Idle+Walk_F` animator & sideways strafe without directional clips or stride matching | Upgraded `EnemyAnimator.controller` with 8-way 2D Freeform Directional `CombatLocomotion` (`Walk01_*` + `Run01_*`) and drove `(MoveX, MoveZ)` + `animator.speed` from actual post-`Move` world displacement; locked via `EnemyAnimatorAndMovement_Uses8WayCombatLocomotionAndMatchesGroundVelocity`. |
| Zone 6 (*Thiên Đỉnh Đài*) appeared dull/gray due to untextured flat materials and plain cube landmarks | Textured all Stage 2 stone/altar materials (`AltarCourtFloor`, `AltarInnerDial` basalt+ember glow, `ImperialGold`, `SolarCoreGlow`) and sculpted 3-tier stele, Double Armillary Crown, concentric gold rings, framed stairways, and 4 glowing Brazier Sanctuary Towers; enforced textured `_BaseMap` in EditMode Gate 6. |
| Zone 6 (*Thiên Đỉnh Đài*) required killing all 3 enemies to unlock `Portal_S2_ToLavaBossArena` instead of having an interactive summit mechanism | Built `SolarAlignmentAltar` (*Hội Tụ 3 Gương Nhật Quỹ*) with 3 `BronzeSunMirror`s (with Ink & Ember `[E]` prompts & trigger-safe raycasts ignoring `ZoneBannerTrigger`/enemies), dynamic gnomon acceleration + Solar Flare escalation, and Northward Conduit Beam unlocking the Boss Portal directly; locked via live PlayMode test while Camp Z6-Vanguard still guards the optional *Solar Crown Ring* chest. |
| Baseline combat regression risk in existing 84 PlayMode tests | Guarded every `PlayerController` Sunburn hook with `ActiveSunburn != null` and preserved 2-owned/0-equipped relic baseline; verified **109/109 PlayMode PASS**. |
