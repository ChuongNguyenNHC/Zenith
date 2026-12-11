# Task Breakdown: Sunburn Initiative (V1)

## Module 1: `sunburn-core`

- [x] Task 1.1: Implement `SunburnTypes.cs`, `SunExposureSensor.cs`, and `PlayerSunburnController.cs`
  - Acceptance: Player-only `0–100` gauge, DirectionalLight raycast sensor (`0.10s` cadence, ignores player & triggers), 3 tiers (`Stable`, `ScorchedEdge`, `Sunburned`), Parry/Avoid `-15` + `1.5s` pause, passive Block in sun `+8`, non-lethal `4 HP/s` burn floor at `1 HP`, Cooled buff, VFX aura, clean provider API & events.
  - Verify: `SunburnCorePlayModeTests` 7/7 passed.
  - Files: `Assets/Scripts/Sunburn/SunburnTypes.cs`, `Assets/Scripts/Sunburn/SunExposureSensor.cs`, `Assets/Scripts/Sunburn/PlayerSunburnController.cs`, `Assets/Scripts/Combat/PlayerHealth.cs`

- [x] Task 1.2: Wire minimal opt-in hooks into `PlayerController`, `ZenithGameplayHUD`, and `LocalizationService`
  - Acceptance: `PlayerController` applies Sunburn damage (`×1.15`), posture break (`×1.10`), structure regen (`×0.50` / `0.0`), Parry/Avoid/Block notifications, and Consumables `[1–3]` cooling/immunity ONLY when `PlayerSunburnController` is present & active (100% baseline `1.0×` otherwise). `ZenithGameplayHUD` renders thin Ink & Ember Sunburn bar beneath Structure bar (hidden when inactive), status badges, Solar Flare micro-banner, and subtle lens pulse with full VI/EN keys.
  - Verify: `SunburnCorePlayModeTests` + all 84 legacy ZENITH PlayMode tests passed (97/97 total).
  - Files: `Assets/Scripts/Player/PlayerController.cs`, `Assets/Scripts/UI/HUD/ZenithGameplayHUD.cs`, `Assets/Scripts/UI/Settings/LocalizationService.cs`

- [x] Task 1.3: Write and run `SunburnCorePlayModeTests.cs`
  - Acceptance: All 7 unit & PlayMode assertions pass (sensor sun/shade, rates, all 3 tiers, burn floor `>= 1 HP`, Parry/Avoid/Block, Items `1–3`, HUD show/hide, zero baseline drift).
  - Verify: Unity CLI `-runTests -testPlatform PlayMode` passed 7/7.
  - Files: `Assets/Tests/PlayMode/SunburnCorePlayModeTests.cs`

## Module 2: `sunburn-env-mechanics`

- [x] Task 2.1: Implement `SolarFlareController.cs`, `SunShadeCanopy.cs`, `CanopyRopeAnchor.cs`, and `SundialGnomonRotator.cs`
  - Acceptance: 28s Solar Flare cycle (`19s` calm → `3s` telegraph → `6s` `×2.5` exposure), light/HUD modulation; rolled-up `SunShadeCanopy` + `CanopyRopeAnchor` (`IDamageable`) unfurling solid shade canopy when hit by Kunai/melee; deterministic rotating `SundialGnomonRotator` casting real shade tracked by `SunExposureSensor`.
  - Verify: `SunburnEnvMechanicsPlayModeTests` passed.
  - Files: `Assets/Scripts/Sunburn/Env/SolarFlareController.cs`, `Assets/Scripts/Sunburn/Env/SunShadeCanopy.cs`, `Assets/Scripts/Sunburn/Env/CanopyRopeAnchor.cs`, `Assets/Scripts/Sunburn/Env/SundialGnomonRotator.cs`

- [x] Task 2.2: Implement `WaterJarInteractable.cs`, `CooledPuddle.cs`, `BronzeSunMirror.cs`, `SunSealGate.cs`, and wet Thunder Ring synergy
  - Acceptance: Breakable `WaterJarInteractable` (`IDamageable`) spawns `8s` `CooledPuddle` (`-50` Sunburn + `4s` Cooled + Thunder Ring Tier 2 radius boost `3.2m → 5.4m` in `PlayerController.TriggerThunderShockwave`); `[E]`-rotatable `BronzeSunMirror` casts visible sunbeam only when sunlit and unlocks `SunSealGate` after `1.2s` beam lock.
  - Verify: `SunburnEnvMechanicsPlayModeTests` passed 5/5.
  - Files: `Assets/Scripts/Sunburn/Env/WaterJarInteractable.cs`, `Assets/Scripts/Sunburn/Env/CooledPuddle.cs`, `Assets/Scripts/Sunburn/Env/BronzeSunMirror.cs`, `Assets/Scripts/Sunburn/Env/SunSealGate.cs`, `Assets/Scripts/Player/PlayerController.cs`

- [x] Task 2.3: Write and run `SunburnEnvMechanicsPlayModeTests.cs`
  - Acceptance: All 5 environmental systems pass end-to-end PlayMode tests including real `ThrowingKunaiProjectile` impact on rope anchor & water jar.
  - Verify: Unity CLI `-runTests -testPlatform PlayMode` passed 5/5.
  - Files: `Assets/Tests/PlayMode/SunburnEnvMechanicsPlayModeTests.cs`

## Module 3: `sunburn-world-map` (`scenario-unity-world-building`)

- [x] Task 3.1: Implement `Stage2TerrainRecipe.cs`, `Stage2ZoneManifest.cs`, and `Stage2AmbientDesertFX.cs`
  - Acceptance: Pure deterministic `1025×1025` heightmap generator (`seed = 202602`, `Hash = 0xB955AFE0AEF7F102`) with 6 desert-canyon basins, thermal erosion, slope-aware A* paths (`MaxRoadGrade = 9.76% <= 10%`), 4-layer splat maps (`14.5% / 16.3% / 63.5% / 5.6%`), continuous perimeter canyon rim (`>= 38m` at all 360° bearings).
  - Verify: `Stage2SunburnWorldEditModeTests` Gates 1, 2, 5 passed.
  - Files: `Assets/Scripts/Sunburn/World/Stage2TerrainRecipe.cs`, `Assets/Scripts/Sunburn/World/Stage2ZoneManifest.cs`, `Assets/Scripts/Sunburn/World/Stage2AmbientDesertFX.cs`

- [x] Task 3.2: Implement `Stage2SunburnWorldBuilder.cs` and generate `Stage2_SunburnGym.unity` & `Stage2_SunburnRidge.unity`
  - Acceptance: Idempotent Editor builder generates Level Gym (ramps `30°/35°/40°/45°`, steps, jumps, doors `1.4m/2.0m/2.5m/3.5m`, interactive Sunburn lanes) AND full `520m × 520m` 6-zone **Xích Nhật Cốc** (`TerrainData` persisted BEFORE `SetAlphamaps`, `Detail Patch = 16`, 4 handpainted desert layers, 3 URP-lit Sandy rock variants, modular desert ruins/pergolas snapped to `2.5m` grid, `SolarFlareController`, canopies, water jars, mirrors, seal gate, 7 chests, 10 empty `EnemyZone` markers, Zone 6 Sundial Arena with 38m Obelisk & rotating gnomon, sunny skybox & desert fog) and registers `Stage2_SunburnRidge.unity` in `EditorBuildSettings`.
  - Verify: Unity CLI `-executeMethod Stage2SunburnWorldBuilder.BuildAllFromCli` exited 0 with zero errors.
  - Files: `Assets/Editor/Stage2SunburnWorldBuilder.cs`, `Assets/Scenes/Stage2_SunburnGym.unity`, `Assets/Scenes/Stage2_SunburnRidge.unity`, `Assets/Materials/Stage2/*`

- [x] Task 3.3: Write and run EditMode & PlayMode World Audits + Full Regression Suite
  - Acceptance: `Stage2SunburnWorldEditModeTests` (5/5 PASS) AND `Stage2SunburnMapPlayModeTests` (1/1 PASS) AND full PlayMode suite (97/97 PASS — 13 Sunburn + 84 existing ZENITH tests).
  - Verify: Unity CLI EditMode & PlayMode XML reports show 0 failed tests.
  - Files: `Assets/Tests/EditMode/Zenith.EditModeTests.asmdef`, `Assets/Tests/EditMode/Stage2SunburnWorldEditModeTests.cs`, `Assets/Tests/PlayMode/Stage2SunburnMapPlayModeTests.cs`

- [x] Task 3.4: Run Visual & Performance Audit (`Stage2SunburnVisualAudit.cs`) and visually inspect all screenshots
  - Acceptance: 16 URP GPU captures (`gym_overview`, `gym_arches`, 7 Fog-OFF layout + 7 Fog-ON look) generated + visually inspected via `read_file`: **16/16 PASS**, `0.00%` magenta across every frame, `0` missing scripts, `0` error/Standard shaders, `688` MeshRenderers (`~82,318` triangles), fog aerial saturation delta `0.632 → 0.551` & eye-level delta `0.018 < 0.05`.
  - Verify: All captures visually inspected and verdict written to `Docs/Stage2_Sunburn_World_Audit.md`.
  - Files: `Assets/Editor/Stage2SunburnVisualAudit.cs`, `Docs/Stage2_Sunburn_World_Audit.md`
