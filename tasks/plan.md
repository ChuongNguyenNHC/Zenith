# Implementation Plan: Sunburn Initiative (V1)

> **Status:** All 3 slices implemented and verified (**5/5 EditMode**, **97/97 PlayMode**, **16/16 Visual URP Captures**).

Grounded in:
- [spec/capability-map.md](../spec/capability-map.md)
- [spec/SPEC-sunburn-core.md](../spec/SPEC-sunburn-core.md)
- [spec/SPEC-sunburn-env-mechanics.md](../spec/SPEC-sunburn-env-mechanics.md)
- [spec/SPEC-sunburn-world-map.md](../spec/SPEC-sunburn-world-map.md)

## Component Architecture & Dependency Flow

```
[Stage 1: sunburn-core]
  SunburnTypes + SunExposureSensor + PlayerSunburnController
    ├── PlayerHealth (ApplyHeatBurnDamage, non-lethal floor >= 1 HP)
    ├── PlayerController (optional hooks: damage/posture/structure multipliers, Parry/Avoid/Block/Item1-3 callbacks)
    ├── LocalizationService (VI/EN Sunburn keys)
    └── ZenithGameplayHUD (auto-hidden thin Sunburn bar + badges + solar flare telegraph + lens pulse)
         │
         ▼
[Stage 2: sunburn-env-mechanics]
  SolarFlareController (28s cycle -> SetExternalExposureMultiplier + SolarFlareBannerBridge)
  SunShadeCanopy + CanopyRopeAnchor (standalone .cs, IDamageable -> Kunai/melee unfurls solid shade canopy)
  WaterJarInteractable + CooledPuddle (IDamageable -> -50 Sunburn, 4s Cooled, Thunder Ring 3.2m -> 5.4m)
  BronzeSunMirror + SunSealGate (standalone .cs, [E] rotate -> beam unlocks secret alcove/gate)
  SundialGnomonRotator (Zone 5 Wind Tower & Zone 6 rotating directional shadow casters)
         │
         ▼
[Stage 3: sunburn-world-map (scenario-unity-world-building)]
  Stage2TerrainRecipe (pure deterministic 1025x1025 heightmap, erosion, A* roads <= 10%, 4-layer splat, audit math)
  Stage2ZoneManifest (locked metrics, 6 desert-canyon zones, bookmarks, anchors, interactables)
  Stage2AmbientDesertFX (dust motes, wind sway, volumetric god-ray alignment)
  Stage2SunburnWorldBuilder (Editor CLI builder -> Stage2_SunburnGym.unity + Stage2_SunburnRidge.unity)
  Stage2SunburnVisualAudit (Editor CLI capture -> fog-off/fog-on/zone/gym PNGs + JSON audit verdict)
```

## Implementation Order & Verification Checkpoints (Verified Results)

1. **Slice 1 — `sunburn-core`:** ✅ Complete
   - Implemented `SunburnTypes.cs` (+ `SolarFlareBannerBridge`), `SunExposureSensor.cs`, `PlayerSunburnController.cs`.
   - Added minimal zero-drift hooks to `PlayerHealth.cs`, `PlayerController.cs`, `LocalizationService.cs`, `ZenithGameplayHUD.cs`.
   - **Checkpoint 1:** `SunburnCorePlayModeTests` **7/7 PASS**, existing Dojo baseline verified `1.0×`.

2. **Slice 2 — `sunburn-env-mechanics`:** ✅ Complete
   - Implemented `SolarFlareController.cs`, `SunShadeCanopy.cs`, `CanopyRopeAnchor.cs`, `WaterJarInteractable.cs`, `CooledPuddle.cs`, `BronzeSunMirror.cs`, `SunSealGate.cs`, `SundialGnomonRotator.cs`.
   - Wired `CooledPuddle.TryGetWetShockwaveBonus` (`3.2m → 5.4m`) into `PlayerController.TriggerThunderShockwave` and `SolarFlareBannerBridge` into `ZenithGameplayHUD`.
   - **Checkpoint 2:** `SunburnEnvMechanicsPlayModeTests` **5/5 PASS**.

3. **Slice 3 — `sunburn-world-map` (`scenario-unity-world-building`):** ✅ Complete
   - Implemented `Stage2TerrainRecipe.cs` (global Shepard elevation field + `<= 6.8%` bidirectional road slope clamp + radial & box perimeter rim), `Stage2ZoneManifest.cs`, `Stage2AmbientDesertFX.cs`, `Stage2SunburnWorldBuilder.cs`, `Stage2SunburnVisualAudit.cs`.
   - Generated `Assets/Scenes/Stage2_SunburnGym.unity` & `Assets/Scenes/Stage2_SunburnRidge.unity` (`HeightHash = 0xB955AFE0AEF7F102`, `MaxRoadGrade = 9.76%`).
   - **Checkpoint 3 (EditMode Gates):** `Stage2SunburnWorldEditModeTests` **5/5 PASS** (including Built-in `Standard` shader rejection).
   - **Checkpoint 4 (PlayMode Integration + Full Regression):** `Stage2SunburnMapPlayModeTests` **1/1 PASS** & full Zenith suite **97/97 PASS** (0 regressions).
   - **Checkpoint 5 (Visual & Performance Gate):** `Stage2SunburnVisualAudit.CaptureAllFromCli` produced **16/16 PASS** (`0.00%` magenta, `688` MeshRenderers, `~82,318` triangles, visually inspected via `read_file`; verdict in `Docs/Stage2_Sunburn_World_Audit.md`).

## Risks, Discoveries & Mitigations (As Shipped)

| Risk / Discovery | Mitigation Applied |
|---|---|
| `TerrainData` alphamaps wiped on fresh reload (`world.splat_lost` trap) | Called `AssetDatabase.CreateAsset(terrainData, path)` + `SaveAssets()` BEFORE `SetAlphamaps`; verified non-lost across all 4 layers in EditMode Gate 2b. |
| Multiple `MonoBehaviour` classes in one `.cs` file fail Unity scene serialization (`SunSealGate`, `CanopyRopeAnchor`) | Split into standalone `SunSealGate.cs` & `CanopyRopeAnchor.cs` files matching class names 1:1. |
| Road-vs-road overstamping at canyon junctions causing `> 10%` slopes | Replaced per-road linear lerps with one globally consistent Shepard elevation field (`SampleGlobalRoadElevation`) + bidirectional slope clamp → `MaxRoadGrade = 9.76% <= 10%`. |
| Third-party `SandyRock` prefabs shipping with Built-in `Standard` shader (magenta in URP) | Assigned persisted URP Lit `Stage2_SandyRock.mat` (`rocks_sandy_small_Albedo.tga` + `rocks_small_Normal.tga`) + added `Standard` shader ban to EditMode Gate 4. |
| Inherited dark Dojo lightmap on cloned Stage 2 Gym/Map | Added `Lightmapping.ClearLightingDataAsset()` + `LightmapSettings.lightmaps = Array.Empty<LightmapData>()` in `ConfigureDesertLighting`. |
| Missing TMP Unicode glyphs (`☀`, `☾`) in `BeVietnamPro-SemiBold SDF` | Replaced with localized VI/EN short labels (`NẮNG`/`SUN`, `RÂM`/`SHADE`) in `LocalizationService`. |
| Baseline combat regression in existing 84 PlayMode tests | Guarded every `PlayerController` Sunburn hook with `ActiveSunburn != null`; verified **97/97 PlayMode PASS**. |
