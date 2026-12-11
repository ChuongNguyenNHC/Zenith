# Spec: Sunburn World & Level Map (`sunburn-world-map`) — V1

Status: **Implemented, Hardened & Verified** (EditMode **6/6**, PlayMode **109/109**, Visual URP Audit **22/22** — `Docs/Stage2_Sunburn_World_Audit.md`)

## Objective

Design, generate, and mechanically audit **Stage 2: Xích Nhật Cốc (*Sunburn Ridge*)** (`Assets/Scenes/Stage2_SunburnRidge.unity`) plus its prerequisite **Level Gym** (`Assets/Scenes/Stage2_SunburnGym.unity`), strictly executing the methodology and measurable quality gates of **`scenario-unity-world-building`** on Unity `6000.6.7f1` / URP `17.6.0`:

- **Structure before content:** Lock character & camera metrics first in `Stage2_SunburnGym.unity`, lock `TerrainData` resolution (`1025×1025`, `heightmapPixelError = 2`) & `Detail Resolution Per Patch = 16` and persist the `TerrainData` asset BEFORE painting splat alphamaps.
- **Non-destructive & deterministic:** Single idempotent C# Editor recipe (`Stage2SunburnWorldBuilder.cs`) with fixed seed (`seed = 202602`) producing identical heightmap hash, erosion, slope-aware A* canyon paths (`grade <= 10%`), 4-layer splat, KayKit/Wuxia ruins, braziers, shade canopies, jars, mirrors, 10 live enemy camps, 8 chests, 6 supply caches, 2 connected stage portals, lighting, and fog on every regeneration.
- **6 Isolated Desert-Canyon Zones (`520m × 520m`, Kishōtenketsu pacing):**
  - **Zone 1 — Cổng Hẻm Nắng & Trạm Nước (South Spawn, `(0, -162)`, Player Spawn `(0, -172)`, `Y = 4.0m`):** Safe onboarding (`0` enemies) — 3 intermittent shade canopies on `2.5m` grid, 4 Water Jars, 1 Common Chest, 2 world supply pickups, **Return Portal to Dojo (`ZenithUnity`)**, and unobstructed sightline (`dot >= 0.70`) through the `5.0m × 5.2m` Canyon Sun Gate toward the distant `38m` **Thiên Đỉnh Obelisk**.
  - **Zone 2 — Dịch Trạm Bỏ Hoang (South-West, `(-114, -76)`, `Y = 6.5m`):** Desert waystation pavilion (flush `0.24m` plinth + 4 beveled `14°` approach ramps + overhanging Wuxia shade roof) + deployed pergola + **2 rolled-up Kunai-release `SunShadeCanopy` awnings**, 4 Water Jars, **2 live camps (5 enemies)**, 1 Common Chest + 1 sealed Rare Chest (*Tiger Beads*).
  - **Zone 3 — Hẻm Gió Cát Liệt Nhật (Mid-West, `(-116, 42)`, `Y = 10.5m`):** Sculpted sandstone corridor tuned for the `28s` **Solar Flare** rhythm — 4 KayKit-dressed stone shade arches spaced `~20m` apart, 1 rolled-up Kunai canopy, 3 Water Jars, 2 supply pickups, **2 live camps (5 enemies)**, 1 sealed Rare Chest (*Void Sigil*).
  - **Zone 4 — Cổ Trấn Gương Đồng (Center-North Hub, `(0, 46)`, `Y = 13.0m`):** Modular 2-story desert outpost pavilion (flush `0.24m` plinth + 4 perimeter ramps) + sunlit plaza with **2 `BronzeSunMirror`s** unlocking a **`SunSealGate`** treasure vault (*Jade Sun Fan*), 2 shade canopies, 3 Water Jars, **3 live camps (7 enemies)**, 1 sealed Rare Chest (*Thunder Ring*).
  - **Zone 5 — Hồ Cạn Khô (Mid-East, `(122, 34)`, `Y = 9.5m`):** Cracked dry lakebed anchored by a rotating **Wind Banner Shade Tower (`SundialGnomonRotator`)**, ring of 5 Water Jars, 4 flame-brazier sandstone shore pillars, 2 supply pickups, **2 live camps (6 enemies)**, 1 sealed Rare Chest (*Iron Gourd*).
  - **Zone 6 — Thiên Đỉnh Đài / Imperial Solar Sanctuary (North Summit, `(0, 170)`, `Y = 19.50m`):** Monumental multi-tiered **Solar Temple Sundial Arena** using richly textured URP PBR stone & volcanic-bronze solar mosaic materials (zero flat gray surfaces!): `52m` sunlit golden-ochre sandstone court (`Stage2_AltarCourtFloor.mat`) + `26m` scorched basalt-bronze inner dial veined with warm solar-ember glow (`Stage2_AltarInnerDial.mat`), both using **exact flat convex `MeshCollider`s — zero invisible sphere domes!**, concentric burnished Imperial Gold & terracotta inlaid rings, 12 golden sun-rays & rune plinths, **8 grand `15°` beveled approach stairways (`0.00m` lip)** framed on cardinal axes by red-stone curbs, KayKit `pillar_decorated` gateposts, crimson banners & blazing torches, crowned by the **sculpted 3-tier `30m` Imperial Solar Stele** with 5 gold collar bands, crimson lacquer ribs, corner flame buttresses, **Double Orthogonal Golden Armillary Crown + glowing Solar Core Orb** & rotating `22m` gnomon shadow blade, **Zone 6 Summit Progression Mechanism (*Hội Tụ 3 Gương Nhật Quỹ*):** **3 rotatable `BronzeSunMirror`s** (West `(-17.5, 170)`, East `(+17.5, 170)`, South-East `(+11.31, 158.69)`, all clear of `x = 0` approach corridor, towers & water jars) linked to **`Z6_SolarAlignmentAltar`** (3 sculpted receptor orbs + inlaid golden floor sightline channels + Northward Conduit Beam) that escalates gnomon speed & Solar Flare tension before breaking the seal on **`Portal_S2_ToLavaBossArena`** without requiring enemy wipes, **4 corner Wuxia Solar Brazier Sanctuary Towers** (warm amber PointLights + rooftop cauldrons), 4 outer ruined stone monoliths, 4 Water Jars, 2 supply pickups, and **Camp Z6-Vanguard (3 elites)** pressuring the ritual & guarding the optional Boss Chest (*Solar Crown Ring*).

## Locked World & Character Metrics (`scenario-unity-world-building` Gate 1)

| Metric | Locked Value | Source / Constraint |
|---|---|---|
| Target Platform & Frame Budget | Multi-Platform (`Windows x64`, `Linux x64`, `WebGL itch.io`, `Android APK`, `macOS`), `60 FPS` (`16.67 ms`), 1 resident scene | Zenith Multi-Platform Pipeline + `scenario-unity-world-building` |
| World Footprint | `520 m × 520 m` (height range `0..78 m`), centered at `(0, 0)` | Matches `Stage1_MountainForest` |
| `TerrainData` Heightmap Resolution | `1025 × 1025` (`2^10 + 1`, `~0.508 m/texel`, `heightmapPixelError = 2`) | `scenario-unity-world-building` Gate 2 |
| `TerrainData` Alphamap / Detail Patch | Alphamap `512 × 512`, `Detail Resolution = 512`, `Detail Resolution Per Patch = 16` | Unity 6 Terrain manual |
| Terrain Splat Layers | Exactly **4** layers: (0) Sun-Baked Sand, (1) Red Sandstone Clay, (2) Steep Canyon Rock (`slope >= 24°`), (3) Packed Canyon Road / Dry Lakebed | 1 splat pass, 4 layers max |
| Character Capsule & Movement | `height 2.0 m`, `radius 0.35 m`, `center (0, 0.05, 0)`, `slopeLimit 45°`, `stepOffset 0.30 m` (zeroed while airborne!), `jumpHeight 1.65 m`, `walk 3.8 m/s`, `sprint 7.0 m/s`, `dodge 13.2 m/s` | `PlayerController.cs` & `ZenithUnity.unity` |
| Walkable Step & Ramp Clearance | All platform/plinth vertical edges `<= 0.24 m` (`<= stepOffset 0.30 m`) OR bridged by `<= 14°` approach ramps (`SundialOuterDisc_52m` 8 ramps, Pavilions 4 ramps, `StageTransitionPortal` base `0.20 m`) | Post-playtest walkability contract |
| Camera Boom | `boom 5.0 m` (`minZoom 3.2 m`), `pivotOffset (0.24, 0.52, 0)`, `collisionRadius 0.22 m`, `FOV 62°` | `ThirdPersonCamera.cs` |
| Walkable Slope & Road Grade | Walkable terrain/ramps `<= 40°` (`slopeLimit - 5°`); A* main roads `<= 10%` grade (`<= 5.7°`) | `scenario-unity-world-building` Gate 2 & 3 |
| Arch / Doorway / Overhang Clearance | Minimum doorway/arch `>= 2.5 m wide × 3.2 m tall`; Kit grid `2.5 m`, story `3.0 m`, yaw multiples of `90°` | `scenario-unity-world-building` Gate 3 & 4 |
| Collider Fidelity & Anti-Dome Gate | ZERO flattened-cylinder `CapsuleCollider` domes; every non-trigger collider across all 5 playable scenes satisfies `col.size <= vis.size * 1.45 + 0.45` on X, Y, Z | EditMode **Gate 6** + `ZenithColliderAndShadeAudit` |
| Edge-of-World Containment | Continuous `38–58 m` sandstone canyon rim enclosing all 6 zones (`360°` verified) | `scenario-unity-world-building` Gate 5 |
| Guidance & Spawn Sightline | Spawn forward dot product to Zone 6 Obelisk landmark `>= 0.70`; unobstructed eye-to-obelisk vista | `scenario-unity-world-building` Gate 5 |
| Dressing Discipline | Exactly **3** rock variants (`Sandy/Small_Rock_000..002`, URP Lit + convex `MeshCollider` shade/collision) + URP KayKit columns (`FitLocalSpaceBoxCollider`), zero floating props (`hover <= 0.08m`), `>= 7.5 m` clear road corridors | Firewatch rule in `critique.md` |

## Tech Stack

- **Engine:** Unity `6000.6.7f1` (URP `17.6.0`), built-in `Terrain` / `TerrainData`, `Cinemachine 6.6.0`
- **Reused Repo Assets:** `Handpainted_Grass_and_Ground_Textures`, `Meanwhile On The Moon/Stylized Rocks Sample/Prefabs/Sandy` (`Small_Rock_000..002`, persisted URP Lit `Stage2_SandyRock.mat` + convex `MeshCollider`), `Assets/Boss/Environment/KayKit/` (`pillar_decorated`, `column`, `banner_red`, `rubble_half`, `torch_mounted` re-materialized to URP Lit), `Rising flame.mat` braziers, `Fantasy Skybox FREE/Cubemaps/Classic/FS000_Day_01.mat`, `Stage1_VolumetricSunShafts.mat`, `Chest_Common.prefab`, `Chest_Rare.prefab`
- **Zero New UPM Packages:** Keeps `Packages/manifest.json` completely untouched.

## Commands

```powershell
# 1. Wire & rebuild full connected campaign (Stage 2 Gym + Stage 2 Ridge + Dojo Hub + Stage 1 Mountain Forest)
& "C:\Program Files\Unity\Hub\Editor\6000.6.7f1\Editor\Unity.exe" -batchmode -nographics -projectPath "C:\Users\khang\OneDrive\Desktop\Zenith" -executeMethod ZenithCampaignWiringSetup.WireAllFromCli -quit -logFile "Logs\campaign-wire.log"

# 2. Run EditMode World, Determinism & Anti-Dome Collider Audits (6/6)
& "C:\Program Files\Unity\Hub\Editor\6000.6.7f1\Editor\Unity.exe" -batchmode -nographics -projectPath "C:\Users\khang\OneDrive\Desktop\Zenith" -runTests -testPlatform EditMode -testResults "Logs\editmode-stage2.xml" -logFile "Logs\editmode-stage2.log"

# 3. Run PhysX Collider & Stage 2 Shade Diagnostic across all 5 playable scenes
& "C:\Program Files\Unity\Hub\Editor\6000.6.7f1\Editor\Unity.exe" -batchmode -nographics -projectPath "C:\Users\khang\OneDrive\Desktop\Zenith" -executeMethod ZenithColliderAndShadeAudit.RunFromCli -quit -logFile "Logs\collider-audit.log"

# 4. Capture Visual Audit Contact Sheets (graphical batchmode — 22 captures across Gym, Stage 2, Dojo, Stage 1)
& "C:\Program Files\Unity\Hub\Editor\6000.6.7f1\Editor\Unity.exe" -batchmode -projectPath "C:\Users\khang\OneDrive\Desktop\Zenith" -executeMethod Stage2SunburnVisualAudit.CaptureAllFromCli -quit -logFile "Logs\stage2-capture.log"
```

## Project Structure

```
Assets/Scripts/Sunburn/World/
  Stage2TerrainRecipe.cs          → Pure deterministic heightmap (fBm + basins + thermal erosion + global Shepard elevation + A* roads <= 10% + 4-layer splat + deterministic hash)
  Stage2ZoneManifest.cs           → Locked metric constants, 6 zone descriptors, 7 camera bookmarks, POI/landmark anchors
  Stage2AmbientDesertFX.cs        → Lightweight desert dust motes & heat atmosphere
Assets/Editor/
  Stage2SunburnWorldBuilder.cs    → Deterministic builder: Stage2_SunburnGym.unity & Stage2_SunburnRidge.unity + flat MeshCollider Sundial Dais + 8 ramps + boulder/column shade colliders
  Stage2SunburnVisualAudit.cs     → Captures 22 URP frames (Gym, Fog-OFF/Fog-ON, Camps, Dojo, Stage 1) & writes Docs/Stage2_Sunburn_World_Audit.md
  ZenithColliderAndShadeAudit.cs  → Full 5-scene PhysX collider & Stage 2 shadow raycast audit tool
Assets/Scenes/
  Stage2_SunburnGym.unity         → Metric validation gym
  Stage2_SunburnRidge.unity       → Complete 520m × 520m Stage 2 playable desert-canyon level
Assets/Materials/Stage2/          → Persisted TerrainData, 4 TerrainLayers, Desert URP Material assets
Assets/Tests/EditMode/
  Stage2SunburnWorldEditModeTests.cs → 6 EditMode gates (Determinism, TerrainData/Splat, Road Grade, Guidance/Edge, Kit/Shaders, Gate 6 Anti-Dome & Oversized Collider audit across all 5 scenes)
Assets/Tests/PlayMode/
  Stage2SunburnMapPlayModeTests.cs   → Live Gym & Stage 2 mechanics integration test
```

## Testing Strategy & Quality Gates (Direct Mapping to `scenario-unity-world-building`)

1. **Gate 1 (Spec & Determinism):** Running `Stage2TerrainRecipe.Build(seed)` twice yields identical `HeightHash` (`0xB955AFE0AEF7F102`), `0` NaNs, `7` A* roads.
2. **Gate 2 (Terrain):** `heightmapResolution == 1025`, `detailResolutionPerPatch == 16`, `terrainLayers.Length == 4`, persisted alphamaps non-lost across all 4 layers, every A* road segment grade `<= 10%` (`9.76%`).
3. **Gate 3 (Gym & Metrics):** `Stage2_SunburnGym.unity` verifies capsule fit, ramp walkability (`40°` pass, `45°` steep), jump clearance (`1.65m`), and camera boom clip ratios across doorway widths.
4. **Gate 4 (Kit & Placement):** All modular shade canopies snap to `2.5m` grid, yaw multiples of `90°`, `hover <= 0.08m`, `0` missing scripts, `0` error or Built-in `Standard` shaders.
5. **Gate 5 (Guidance & Edge):** Spawn sightline dot product to Zone 6 Obelisk `>= 0.70`, unobstructed eye-to-obelisk vista, `360°` perimeter canyon rim containment `>= 38m`.
6. **Gate 6 (Collider Fidelity, Anti-Dome & Textured Altar):** `SundialOuterDisc_52m` and `SundialBronzeDial_26m` use flat `MeshCollider` (`size.y < 1.5m`) AND textured PBR `_BaseMap` materials (never flat untextured gray!), ZERO domed `CapsuleCollider`s and ZERO oversized/rotated non-trigger colliders across all 5 playable scenes.
7. **Gate 7 (Visual Look & Live PlayMode):** 22 URP visual captures inspected (`0.00%` magenta) + live PlayMode tests proving Zone 6 walkability, clean jump physics, 11/11 shade spots halting burn with `0` HP loss, enemy HP bars shrinking immediately on hit, 8-way grounded enemy locomotion, and Zone 6's 3-Mirror Solar Alignment Ritual unlocking the Boss Portal without killing enemies.

## Boundaries

- **Always:**
  - Persist `TerrainData` as an asset (`AssetDatabase.CreateAsset`) BEFORE calling `SetAlphamaps`.
  - Replace `CapsuleCollider` with flat convex `MeshCollider` on EVERY wide/flattened `PrimitiveType.Cylinder` platform.
  - Fit rotated prop `BoxCollider`s in **local mesh space** (`ZenithEncounterBuilderUtility.FitLocalSpaceBoxCollider`) so X/Z never swap.
  - Visually inspect rendered captures after geometry/lighting changes.
- **Never:**
  - Leave magenta/error/`Standard` shaders, missing script references, invisible dome colliders, or steps `> 0.30m` without ramps on playable paths.
  - Modify `Packages/manifest.json`.

## Success Criteria

- [x] Both `Stage2_SunburnGym.unity` and `Stage2_SunburnRidge.unity` build cleanly and deterministically (`Seed = 202602`, `HeightHash = 0xB955AFE0AEF7F102`, `MaxRoadGrade = 9.76% <= 10%`).
- [x] All **6/6** `Stage2SunburnWorldEditModeTests` pass (including Gate 6 Anti-Dome & 5-scene Collider Fidelity).
- [x] All live PlayMode map, shade, Zone 6 walkability, Zone 6 Solar Alignment Ritual, enemy HP bar, 8-way enemy locomotion, and anti-air-step jump tests pass (**109/109 PASS**).
- [x] All 22 URP visual audit captures inspected with `0.00%` magenta and written to `Docs/Stage2_Sunburn_World_Audit.md`.
