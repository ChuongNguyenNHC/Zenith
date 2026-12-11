# Capability Map: Sunburn Initiative (V1)

> **Source of truth** for the ZENITH **Sunburn (Liệt Nhật)** player mechanic, environmental sun/shade interactables, and **Stage 2: Xích Nhật Cốc (`Stage2_SunburnRidge.unity`)** world-building initiative built with `scenario-unity-world-building`.

| Module id | Responsibility | Depends on | Status |
|---|---|---|---|
| `sunburn-core` | Player-only Sunburn gauge (`0–100`), `SunExposureSensor` (Directional Light opposite-vector raycast), 3 gameplay tiers (*Stable* / *Scorched Edge* `+15% dmg, +10% posture break, -50% structure regen` / *Sunburned* structure-regen lock + non-lethal `4 HP/s` burn), Parry/Avoid cooling, Block-in-sun heat penalty, Consumables `[1–3]` integration, minimal Ink & Ember HUD bar + `HeatHaze` / lens pulse / SFX feedback | — | **Implemented & Verified** (`SunburnCorePlayModeTests` 7/7) |
| `sunburn-env-mechanics` | Environmental sun/shade gameplay systems: `SolarFlareController` (`28s` cycle: `3s` telegraph + `6s` `×2.5` exposure), `SunShadeCanopy` + `CanopyRopeAnchor` (breakable cover + Throwing Kunai `[4]` rope-release shade deployment), `WaterJarInteractable` + `CooledPuddle` (`-50` Sunburn + `4s` Cooled buff + Thunder Ring Tier 2 AoE amplification `3.2m → 5.4m`), `BronzeSunMirror` + `SunSealGate` (`[E]` rotatable mirror beam burning seal/unlocking secret vault), `SundialGnomonRotator` (rotating Zone 5/6 shadow casters) | `sunburn-core` | **Implemented & Verified** (`SunburnEnvMechanicsPlayModeTests` 5/5) |
| `sunburn-world-map` | Deterministic Unity 6 world-building pipeline (`scenario-unity-world-building`) producing **Level Gym** (`Assets/Scenes/Stage2_SunburnGym.unity`) and **Stage 2: Xích Nhật Cốc** (`Assets/Scenes/Stage2_SunburnRidge.unity`): locked `TerrainData` (`1025×1025`, `Detail Patch = 16`, thermal erosion, 4 height-blended splat layers, slope-aware A* paths `MaxRoadGrade = 9.76% <= 10%`), 6 isolated desert-canyon zones (`520m × 520m`), metric-validated Wuxia/desert overhangs & ruins, landmarks/sightlines/edge containment, URP sun/fog/god-ray atmosphere, and automated EditMode/PlayMode/Visual gates | `sunburn-core`, `sunburn-env-mechanics` | **Implemented & Verified** (EditMode 5/5, PlayMode 1/1, Regression 97/97, Visual 16/16) |

## Build Order

`sunburn-core` → `sunburn-env-mechanics` → `sunburn-world-map`

## Deferred to V2 (Out of Scope for V1)

- `sunburn-boss-arena`: Zone 6 Boss **Xích Nhật Tôn Giả (Solar Warden)** 2-phase AI, destructible mirror pillars (`InkSmoke` temporary shade), and Zenith Noon Phase II cinematics. (In V1, Zone 6 builds the complete **Thiên Đỉnh Đài / Sundial Arena** geometry with rotating `SundialGnomonRotator` shadow and empty `EnemyZone` camp clearings matching `Stage1_MountainForest`.)
- Enemy Sunburn / Heatstroke states (explicitly excluded by user directive: **player-only Sunburn**).
- Two new Sunburn-themed accessories (*Cool Jade Fan*, *Solar Ring*) — deferred until V2 economy balancing.
- Cross-scene portal edits to `ZenithUnity.unity` / `Stage1_MountainForest.unity` — existing shipped scenes remain untouched in V1.

## Module Spec Index

- [SPEC-sunburn-core.md](SPEC-sunburn-core.md)
- [SPEC-sunburn-env-mechanics.md](SPEC-sunburn-env-mechanics.md)
- [SPEC-sunburn-world-map.md](SPEC-sunburn-world-map.md)
