# Spec: Sunburn World & Level Map (`sunburn-world-map`) — V1

Status: **Implemented & Verified** (EditMode 5/5, PlayMode 1/1, Visual URP Audit 16/16 — `Docs/Stage2_Sunburn_World_Audit.md`)

## Objective

Design, generate, and mechanically audit **Stage 2: Xích Nhật Cốc (*Sunburn Ridge*)** (`Assets/Scenes/Stage2_SunburnRidge.unity`) plus its prerequisite **Level Gym** (`Assets/Scenes/Stage2_SunburnGym.unity`), strictly executing the methodology and measurable quality gates of **`scenario-unity-world-building`** on Unity `6000.6.7f1` / URP `17.6.0`:

- **Structure before content:** Lock character & camera metrics first in `Stage2_SunburnGym.unity`, lock `TerrainData` resolution (`1025×1025`) & `Detail Resolution Per Patch = 16` and persist the `TerrainData` asset BEFORE painting splat alphamaps.
- **Non-destructive & deterministic:** Single idempotent C# Editor recipe (`Stage2SunburnWorldBuilder.cs`) with fixed seed (`seed = 202602`) producing identical heightmap hash, erosion, slope-aware A* canyon paths (`grade <= 10%`), 4-layer splat, rock/ruin/canopy/jar/mirror/chest placement, lighting, and fog on every regeneration.
- **6 Isolated Desert-Canyon Zones (`520m × 520m`, Kishōtenketsu pacing):**
  - **Zone 1 — Cổng Hẻm Nắng & Trạm Nước (South Spawn, `(0, -162)`, Player Spawn `(0, -172)`, `Y = 4.0m`):** Safe onboarding — 3 intermittent shade canopies on `2.5m` grid, 4 Water Jars, 1 Common Chest, landmark sightline (`dot >= 0.70`) through the `5.0m × 5.2m` Canyon Sun Gate toward the distant `38m` **Thiên Đỉnh Obelisk** (Zone 6 summit landmark).
  - **Zone 2 — Dịch Trạm Bỏ Hoang (South-West, `(-114, -76)`, `Y = 6.5m`):** Abandoned desert waystation + deployed pergola + **2 rolled-up Kunai-release `SunShadeCanopy` awnings**, 4 Water Jars, 2 empty `EnemyZone` arenas, 1 Common Chest + 1 Rare Chest.
  - **Zone 3 — Hẻm Gió Cát Liệt Nhật (Mid-West, `(-116, 42)`, `Y = 10.5m`):** Sculpted sandstone corridor tuned for the `28s` **Solar Flare** rhythm — 4 stone shade arches spaced `~20m` apart, 1 rolled-up Kunai canopy, 3 Water Jars, 2 empty `EnemyZone` ambushes, 1 Rare Chest.
  - **Zone 4 — Cổ Trấn Gương Đồng (Center-North Hub, `(0, 46)`, `Y = 13.0m`):** Modular 2-story desert pavilion + sunlit plaza with **2 `BronzeSunMirror`s** unlocking a **`SunSealGate`** treasure vault (Rare Chest), 2 shade canopies, 3 Water Jars, 3 empty `EnemyZone` courtyards.
  - **Zone 5 — Hồ Cạn Khô (Mid-East, `(122, 34)`, `Y = 9.5m`):** Cracked dry lakebed with no static center roof, anchored by a rotating **Wind Banner Shade Tower (`SundialGnomonRotator`)**, ring of 5 Water Jars, 4 shore pillars, 2 empty `EnemyZone` clearings, 1 Rare Chest.
  - **Zone 6 — Thiên Đỉnh Đài / Sundial Arena (North Summit, `(0, 170)`, `Y = 19.5m`):** Monumental circular stepped **Sundial Arena** (`52m` outer disc, `26m` inner bronze dial, 12 radial hour-lines) crowned by the **`38m` Thiên Đỉnh Obelisk + Solar Crown** & rotating `SundialGnomonRotator` shadow blade (`22m` arm), 4 perimeter sun-pillars, 4 Water Jars, 1 Boss-tier Chest, and `EnemyZone_Z6_BossAltar` marker ready for V2 Boss integration.

## Locked World & Character Metrics (`scenario-unity-world-building` Gate 1)

| Metric | Locked Value | Source / Constraint |
|---|---|---|
| Target Platform & Frame Budget | Windows PC Desktop, `60 FPS` (`16.67 ms`), 1 resident scene (no streaming needed) | Zenith PC build + `scenario-unity-world-building` |
| World Footprint | `520 m × 520 m` (height range `0..78 m`), centered at `(0, 0)` | Matches `Stage1_MountainForest` |
| `TerrainData` Heightmap Resolution | `1025 × 1025` (`2^10 + 1`, `~0.508 m/texel`, erosion-ready) | `scenario-unity-world-building` Gate 2 |
| `TerrainData` Alphamap / Detail Patch | Alphamap `512 × 512`, `Detail Resolution = 512`, `Detail Resolution Per Patch = 16` | Unity 6 Terrain manual |
| Terrain Splat Layers | Exactly **4** layers: (0) Sun-Baked Sand, (1) Red Sandstone Clay, (2) Steep Canyon Rock (`slope >= 24°`), (3) Packed Canyon Road / Dry Lakebed | 1 splat pass, 4 layers max |
| Character Capsule & Movement | `height 1.8–2.0 m`, `radius 0.35–0.50 m`, `slopeLimit 45°`, `stepOffset 0.30 m`, `jumpHeight 1.65 m`, `walk 3.8 m/s`, `sprint 7.0 m/s`, `dodge 13.2 m/s (0.25s = 3.3m)` | `PlayerController.cs` & `ZenithUnity.unity` |
| Camera Boom | `boom 5.0 m` (`minZoom 3.2 m`), `pivotOffset (0.24, 0.52, 0)`, `collisionRadius 0.22 m`, `FOV 62°` | `ThirdPersonCamera.cs` |
| Walkable Slope & Road Grade | Walkable terrain/ramps `<= 40°` (`slopeLimit - 5°`); A* main roads `<= 10%` grade (`<= 5.7°`) | `scenario-unity-world-building` Gate 2 & 3 |
| Arch / Doorway / Overhang Clearance | Minimum doorway/arch `>= 2.5 m wide × 3.2 m tall` (capsule + camera boom clip checked in Gym); Kit grid `2.5 m`, story `3.0 m`, yaw multiples of `90°` | `scenario-unity-world-building` Gate 3 & 4 |
| Edge-of-World Containment | Continuous `36–58 m` sandstone canyon rim enclosing all 6 zones + perimeter rock walls so player cannot walk off terrain edge; every perimeter sector within `150 m` has a landmark/POI path back | `scenario-unity-world-building` Gate 5 |
| Guidance & Spawn Sightline | Spawn forward dot product to Zone 1 Gate / Zone 6 Obelisk landmark `>= 0.70`; every zone anchor sees a landmark or main road | `scenario-unity-world-building` Gate 5 |
| Dressing Discipline | Exactly **3** rock variants (`Sandy/Small_Rock_000..002`), zero floating/clipping props (`hover <= 0.05m` on terrain origin), no props blocking road corridor (`>= 5.5 m` clear road width) | Firewatch rule in `critique.md` |

## Tech Stack

- **Engine:** Unity `6000.6.7f1` (URP `17.6.0`), built-in `Terrain` / `TerrainData`, `UnityEngine.AI`, `Cinemachine 6.6.0`
- **Reused Repo Assets:** `Handpainted_Grass_and_Ground_Textures` (4 desert/clay/rock textures), `Meanwhile On The Moon/Stylized Rocks Sample/Prefabs/Sandy` (`Small_Rock_000..002`, re-assigned persisted URP Lit `Stage2_SandyRock.mat` with `rocks_sandy_small_Albedo.tga` + `rocks_small_Normal.tga` to prevent Built-in `Standard` magenta rendering), `Fantasy Skybox FREE/Cubemaps/Classic/FS000_Day_01.mat`, `Stage1_VolumetricSunShafts.mat`, `Assets/Prefabs/Props/Chest_Common.prefab`, `Chest_Rare.prefab`
- **Zero New UPM Packages:** Keeps `Packages/manifest.json` completely untouched.

## Commands

```powershell
# 1. Build Level Gym + Stage 2 deterministically via Unity Editor batchmode
& "C:\Program Files\Unity\Hub\Editor\6000.6.7f1\Editor\Unity.exe" -batchmode -nographics -projectPath "C:\Users\khang\OneDrive\Desktop\Zenith" -executeMethod Stage2SunburnWorldBuilder.BuildAllFromCli -quit -logFile "Logs\stage2-build.log"

# 2. Run EditMode World & Determinism Audits (Terrain, Metrics, Kit, Sightlines, Edge, Reachability)
& "C:\Program Files\Unity\Hub\Editor\6000.6.7f1\Editor\Unity.exe" -batchmode -nographics -projectPath "C:\Users\khang\OneDrive\Desktop\Zenith" -runTests -testPlatform EditMode -testFilter "Stage2SunburnWorldEditModeTests" -testResults "Logs\editmode-stage2.xml" -logFile "Logs\editmode-stage2.log"

# 3. Capture Fog-Off, Fog-On, Zone Bookmarks, Gym & Performance Tour (graphical batchmode)
& "C:\Program Files\Unity\Hub\Editor\6000.6.7f1\Editor\Unity.exe" -batchmode -projectPath "C:\Users\khang\OneDrive\Desktop\Zenith" -executeMethod Stage2SunburnVisualAudit.CaptureAllFromCli -quit -logFile "Logs\stage2-capture.log"

# 4. Run Stage 2 PlayMode Integration Tests
& "C:\Program Files\Unity\Hub\Editor\6000.6.7f1\Editor\Unity.exe" -batchmode -nographics -projectPath "C:\Users\khang\OneDrive\Desktop\Zenith" -runTests -testPlatform PlayMode -testFilter "Stage2SunburnMapPlayModeTests" -testResults "Logs\playmode-stage2.xml" -logFile "Logs\playmode-stage2.log"
```

## Project Structure

```
Assets/Scripts/Sunburn/World/
  Stage2TerrainRecipe.cs          → Pure deterministic heightmap (fBm + basins + thermal/hydraulic erosion + slope-aware A* paths + 4-layer splat math + deterministic hash)
  Stage2ZoneManifest.cs           → Locked metric constants, 6 zone descriptors, 10 camera bookmarks, POI/landmark anchors, shade/interactable coordinates
  Stage2AmbientDesertFX.cs        → Lightweight desert dust motes, heat shimmer, god-ray alignment & subtle wind animation
Assets/Editor/
  Stage2SunburnWorldBuilder.cs    → Menu & CLI builder: generates Stage2_SunburnGym.unity & Stage2_SunburnRidge.unity + persists TerrainData BEFORE alphamaps + registers build scenes
  Stage2SunburnVisualAudit.cs     → Captures fog-off / fog-on / gym / zone bookmark PNG contact sheets & writes JSON metrics + audit verdict report
Assets/Scenes/
  Stage2_SunburnGym.unity         → Metric validation gym (ramps 30°/35°/40°/45°, steps, jumps, doors 1.4m/2.0m/2.5m/3.0m with camera clip check, sun/shade/jar/canopy/mirror test pads)
  Stage2_SunburnRidge.unity       → Complete 520m × 520m Stage 2 playable desert-canyon level
Assets/Materials/Stage2/          → Persisted TerrainData, 4 TerrainLayers, VolumeProfile, Desert Skybox/Fog/Material assets
Assets/Tests/EditMode/
  Zenith.EditModeTests.asmdef     → EditMode test assembly referencing Zenith.Runtime
  Stage2SunburnWorldEditModeTests.cs → Determinism hash, TerrainData resolution/patch/splat audit, road grade <= 10%, doorway/kit grid audit, landmark sightline dot >= 0.7, edge containment
Assets/Tests/PlayMode/
  Stage2SunburnMapPlayModeTests.cs → Live scene load of Gym & Stage 2: player fits/walks, sun-to-shade transitions work on real geometry, Solar Flare/jars/canopies/mirrors/sundial function, zero missing shaders/scripts
```

## Code Style

Keep pure heightmap/A*/audit math inside `Assets/Scripts/Sunburn/World/Stage2TerrainRecipe.cs` (so EditMode & PlayMode tests can assert determinism and slope/road invariants directly), while Editor scene assembly & asset persistence live cleanly in `Assets/Editor/Stage2SunburnWorldBuilder.cs`. Never call `SetAlphamaps` before `AssetDatabase.CreateAsset(terrainData, ...)`.

## Testing Strategy & Quality Gates (Direct Mapping to `scenario-unity-world-building`)

1. **Gate 1 (Spec & Determinism):** Running `Stage2TerrainRecipe.Build(seed)` twice yields identical `HeightHash`.
2. **Gate 2 (Terrain):** `heightmapResolution == 1025` (`2^10 + 1`), `detailResolutionPerPatch == 16`, `terrainLayers.Length == 4`, `alphamaps` non-uniform (no `splat_lost` single-layer defect), every A* road segment grade `<= 10%`, zero NaN/spikes/pits.
3. **Gate 3 (Gym & Metrics):** `Stage2_SunburnGym.unity` verifies capsule fit, ramp walkability (`40°` pass, `45°` steep), jump clearance (`1.65m`), and camera boom clip ratios across doorway widths (`2.5m × 3.2m` clears cleanly).
4. **Gate 4 (Kit & Placement):** All modular shade pergolas/arches snap to `2.5m` grid, `Y = groundY` (zero floating `> 0.05m`), yaw multiples of `90°`, no overlapping colliders blocking main roads.
5. **Gate 5 (Guidance & Edge):** Spawn sightline dot product to primary landmark `>= 0.70`; every zone anchor has unobstructed landmark view or stands on main road; continuous canyon rim encloses perimeter (`360°` raycast containment); every POI walks back along road to spawn.
6. **Gate 6 (Visual Look):** Automated capture sheets (`fog-off` layout + `fog-on` look + Gym + Zone 1–6 views) inspected visually via `read_file` — zero blank, black, white, or magenta frames; sun vs. shade contrast reads unmistakably.
7. **Gate 7 (Performance & PlayMode):** Every camera bookmark records triangle/batch stats; PlayMode test loads `Stage2_SunburnRidge.unity` cleanly with zero missing scripts/errors and proves live Sunburn gameplay end-to-end.

## Boundaries

- **Always:**
  - Persist `TerrainData` as an asset (`AssetDatabase.CreateAsset`) BEFORE calling `SetAlphamaps`.
  - Keep `Stage1_MountainForest.unity`, `ZenithUnity.unity`, `LavaBossArena.unity`, and `MainMenu.unity` untouched.
  - Visually inspect rendered captures (fog-off and fog-on) before marking done.
- **Ask first:**
  - Modifying `Packages/manifest.json` or existing Stage 1 / Dojo scenes.
- **Never:**
  - Leave magenta/error shaders, missing script references, or floating props in generated scenes.
  - Hardcode hand-edited scene tweaks that vanish on builder re-run (all geometry must come from the deterministic builder).

## Success Criteria

- [x] Both `Stage2_SunburnGym.unity` and `Stage2_SunburnRidge.unity` build cleanly with 0 errors and are deterministic on re-run (`Seed = 202602`, `HeightHash = 0xB955AFE0AEF7F102`, `MaxRoadGrade = 9.76% <= 10%`, splat coverage `[14.5% / 16.3% / 63.5% / 5.6%]`).
- [x] All `Stage2SunburnWorldEditModeTests` pass (5/5: determinism, persisted TerrainData `1025`/`patch=16`/`4 layers`/non-lost splat, road grade `<= 10%`, kit grid/zero-float/zero-missing-scripts/zero-error-or-Standard-shaders, spawn sightline `dot >= 0.70`, 360° edge containment `>= 38m`).
- [x] All `Stage2SunburnMapPlayModeTests` pass (1/1: real player spawn, Sun/Shade sensing on Zone 1 terrain & deployed canopy shadow, Solar Flare, Water Jars, Kunai canopies, Bronze Mirrors, SunSealGate, Sundials, Chests, active HUD bar).
- [x] Visual contact sheets (`gym_overview`, `gym_arches`, 7 Fog-OFF + 7 Fog-ON captures in `Logs/Stage2-Captures/`, verdict in `Docs/Stage2_Sunburn_World_Audit.md`) inspected visually with **16/16 PASS**, `0.00%` magenta, `~82,318` triangles (`688` MeshRenderers), and clear sun-vs-shade contrast.
- [x] All existing 84 ZENITH PlayMode tests remain green (**97/97 PASS** total).

## Out of Scope (Deferred)

- Zone 6 Boss AI & cinematics (`sunburn-boss-arena` V2).
- Additive multi-scene streaming (`520m × 520m` desert canyon fits comfortably resident in PC RAM, per `scenario-unity-world-building` Stance #7: "Stream only what does not fit").
- Baked lightmaps / APV multi-scene bake (V1 uses crisp real-time URP directional shadows so dynamic rotating sundial & unfurling cloth canopies match shadows 1:1).
