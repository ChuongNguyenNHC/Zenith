# Spec: Sunburn Environmental Mechanics (`sunburn-env-mechanics`) — V1

Status: **Implemented, Hardened & Verified** (`SunburnEnvMechanicsPlayModeTests` 5/5 + Live Stage 2 Shade, Walkability & Zone 6 Solar Alignment Ritual Integration)

## Objective

Build the interactive sun-and-shade world systems that turn **Stage 2: Xích Nhật Cốc** into a dynamic martial-arts playground around `sunburn-core`:

1. **`SolarFlareController` (Đợt Nắng Thiêu):** Periodic high-noon surge (`28s` cycle: `19s` calm → `3s` audio/visual telegraph with sun intensity & god-ray boost → `6s` active flare applying `×2.5` exposure multiplier via `PlayerSunburnController.SetExternalExposureMultiplier`). Multi-instance-safe across all active `PlayerSunburnController` objects; exposes `TriggerEscalationSurge(float telegraphSec)` so the Zone 6 Solar Alignment Ritual triggers climax Solar Flare pressure at `2/3` mirrors.
2. **`SunShadeCanopy` + `CanopyRopeAnchor` (Rèm Bóng Râm):** Overhead cloth shade canopies that cast real URP shadows AND solid non-trigger colliders detected by `SunExposureSensor`. Support **rolled-up suspended state** released cleanly when hit by `ThrowingKunaiProjectile` `[4]` or melee/skill strike (`IDamageable`), smoothly unfurling a wide `5.0m–5.5m` shade canopy with wind sway.
3. **`WaterJarInteractable` + `CooledPuddle` (Lu Nước Cổ):** Sculpted clay water jars breakable by melee attack, skill, or `ThrowingKunaiProjectile` `[4]`. Breaking spawns splash VFX and an `8.0s` `CooledPuddle` (`radius 2.8m`) that immediately cools `-50` Sunburn + applies `4.0s` *Cooled* immunity on contact (iterating all active `PlayerSunburnController` instances cleanly), AND amplifies **Thunder Ring Tier 2 (`ThunderTier2FifthHitShock`)** shockwave radius from `3.2m → 5.4m`.
4. **`BronzeSunMirror` + `SunSealGate` (Gương Đồng Cổ):** `[E]`-rotatable bronze mirror (`45°` increments) with a sleek Ink & Ember world-space `[E] Xoay gương đồng` interact prompt (`ConfigurePromptAssets`) that projects a visible golden sunbeam ray (only when the mirror itself is in direct sunlight, ignoring Player/Enemy capsules and non-optical triggers). Aligning the beam onto a `SunSealGate` for `1.2s` burns away the solar seal and opens the Zone 4 Treasure Vault (*Quạt Ngọc Tị Hỏa*).
5. **`SolarAlignmentAltar` (Nghi Thức Hội Tụ 3 Gương Nhật Quỹ — Zone 6 Summit Progression):** Central Solar Core at the base of Zone 6's `Z6_ZenithSundialObelisk` with 3 sculpted Solar Receptor Orbs + gilded floor sightline channels pointing directly at 3 rotatable `BronzeSunMirror`s (West, East, South-East). Charging each mirror's beam (`0.45s`) permanently locks that mirror's golden beam into the core, ignites its receptor orb + PointLight, and escalates the encounter:
   - **`1/3` aligned:** Rotating `SundialGnomonRotator` accelerates (`18°/s → 24°/s`) + calligraphic `ZoneTitleBannerUI` progress banner.
   - **`2/3` aligned:** Gnomon accelerates further (`24°/s → 30°/s`) + `SolarFlareController.TriggerEscalationSurge(2.5f)` initiates Solar Flare pressure while the player weaves around enemies & shadow cover to align the final mirror.
   - **`3/3` aligned:** Ignites a pulsing golden **Portal Conduit Beam** straight North from the Obelisk Core into `Portal_S2_ToLavaBossArena`, immediately shattering its solar seal (`Unlock()`) **without requiring the player to eliminate all Zone 6 enemies**.
6. **`SundialGnomonRotator` (Kim Nhật Quỹ):** Smoothly rotating monumental sundial gnomon in Zone 5 (Wind Banner Tower) and Zone 6 (Thiên Đỉnh Đài) casting a live moving shadow sweep across the arena floor, directly tracked by `SunExposureSensor` with zero baked trigger volumes; supports live speed escalation via `SetRotationSpeed(float degPerSec)`.

## Tech Stack

- **Engine:** Unity `6000.6.7f1` (URP `17.6.0`), C# (`Zenith.Runtime.asmdef`)
- **Depends On:** `sunburn-core` (`PlayerSunburnController`, `SunExposureSensor`) + existing `IDamageable`, `ThrowingKunaiProjectile`, `PlayerController`, `UIAudioHooks`, `LocalizationService`

## Commands

```powershell
# Run PlayMode tests for environmental mechanics
& "C:\Program Files\Unity\Hub\Editor\6000.6.7f1\Editor\Unity.exe" -batchmode -nographics -projectPath "C:\Users\khang\OneDrive\Desktop\Zenith" -runTests -testPlatform PlayMode -testFilter "SunburnEnvMechanicsPlayModeTests" -testResults "Logs\playmode-sunburn-env.xml" -logFile "Logs\playmode-sunburn-env.log"
```

## Project Structure

```
Assets/Scripts/Sunburn/Env/
  SolarFlareController.cs      → Periodic 28s Solar Flare cycle, telegraph/active URP light + SolarFlareBannerBridge HUD signal (iterates all active PlayerSunburnControllers)
  SunShadeCanopy.cs            → Deployed / rolled-up shade canopy with BuildForEditor() persistent geometry support
  CanopyRopeAnchor.cs          → Standalone MonoBehaviour (IDamageable) hit by Kunai [4] or melee to unfurl SunShadeCanopy
  WaterJarInteractable.cs      → Breakable clay jar (IDamageable) with BuildForEditor() spawning CooledPuddle + splash audio
  CooledPuddle.cs              → 8s cooling zone (-50 Sunburn, 4s Cooled buff, multi-instance safe) + Thunder Ring Tier 2 wet-area boost registry (3.2m -> 5.4m)
  BronzeSunMirror.cs           → [E]-rotatable mirror + live sunbeam LineRenderer + Ink & Ember world-space [E] prompt + ritual lock state (ignores Player/Enemy & non-optical triggers)
  SunSealGate.cs               → Standalone MonoBehaviour solar-sealed stone barrier unlocked after 1.2s sunbeam charge
  SolarAlignmentAltar.cs       → Zone 6 3-Mirror Solar Alignment Ritual core: trigger receptor sphere, 3 glowing receptor orbs + sightlines, gnomon/flare escalation & North Conduit Beam unlocking Portal_S2_ToLavaBossArena
  SundialGnomonRotator.cs      → Deterministic rotating shadow-casting sundial arm & landmark obelisk with live SetRotationSpeed() escalation for Zone 5 & Zone 6
Assets/Tests/PlayMode/
  SunburnEnvMechanicsPlayModeTests.cs → 5 PlayMode tests covering all 5 environmental mechanics end-to-end
```

## Collider & Shade Invariants (Hardened)

- **Flat Cylinder Collider Rule:** Any wide/flat circular platform (`SundialOuterDisc_52m`, `SundialBronzeDial_26m`, `CooledPuddle` disc) MUST NEVER keep Unity `PrimitiveType.Cylinder`'s default `CapsuleCollider` (PhysX enforces `halfHeight >= radius`, turning flat discs into gigantic invisible spheres!). Use an exact flat convex `MeshCollider` on walkable discs and strip colliders on purely visual discs (`CooledPuddle`, `WorldLootPickup` ground halos, `SolarCrownRing`).
- **Visual-Shadow-To-Collider Parity:** Every solid structure that casts a prominent shadow on Stage 2 (`SunShadeCanopy`, `SandstoneArch`, `DesertPavilion`, `VaultAlcove`, `SundialGnomonRotator`, KayKit sculpted `pillar_decorated`/`column`, and scattered `SandyRock` boulders) MUST carry a tight solid collider (local-space `BoxCollider` or convex `MeshCollider`) matching its visual mesh so `SunExposureSensor` matches rendered URP shadows 1:1.
- **Multi-Instance Safety:** `SolarFlareController` and `CooledPuddle` iterate `FindObjectsByType<PlayerSunburnController>(FindObjectsSortMode.None)` instead of caching a single `FindAnyObjectByType`, guaranteeing reliability across additive/multi-player tests and scene reloads.

## Interface Contracts

- `CanopyRopeAnchor` and `WaterJarInteractable` implement existing `IDamageable` so BOTH melee strikes AND `ThrowingKunaiProjectile` trigger them automatically with zero special-case raycast hacks in combat code.
- `CooledPuddle.TryGetWetShockwaveBonus(Vector3 origin, float baseRadius, out float boostedRadius)` allows `PlayerController.TriggerThunderShockwave` to cleanly amplify radius (`3.2m → 5.4m`) when wet.
- `SolarFlareController` exposes `FlarePhase` (`Calm`, `Telegraph`, `Active`), `PhaseTimeRemaining`, `CurrentMultiplier`, and `event Action<FlarePhase> OnPhaseChanged`.

## Testing Strategy

- **PlayMode Tests (`SunburnEnvMechanicsPlayModeTests.cs` — 5/5):**
  1. `SolarFlareController` transitions `Calm → Telegraph → Active → Calm`, applies `×2.5` exposure multiplier during `Active`, and restores `×1.0` in `Calm`.
  2. `ThrowingKunaiProjectile` hitting `CanopyRopeAnchor` unfurls `SunShadeCanopy`, transitioning a sunlit player standing beneath from `IsExposedToSun == true` to `false`.
  3. Breaking `WaterJarInteractable` via `TakeHit` or `ThrowingKunaiProjectile` spawns `CooledPuddle`; stepping inside immediately cools Sunburn by `>= 50` and activates `IsCooled` for `4.0s`, and `CooledPuddle.TryGetWetShockwaveBonus` boosts radius to `5.4m`.
  4. Rotating `BronzeSunMirror` via `RotateStep()` aims sunbeam at `SunSealGate`; holding beam `1.2s` opens the gate and disables its blocker collider.
  5. `SundialGnomonRotator` rotates deterministically and sweeps real shade across a stationary player's `SunExposureSensor`.
- **Live Stage 2 Integration (`SunburnEncountersAndLootPlayModeTests.cs`):** Verifies live Zone 6 rotating Sundial Gnomon blade shading, Zone 1–6 pergola/arch/pavilion shading with zero HP loss, AND the live Zone 6 3-Mirror Solar Alignment Ritual (`1/3 → 2/3 → 3/3` gnomon escalation, Solar Flare surge, Conduit Beam ignition & Boss Portal unlock while all 3 Vanguard enemies remain alive).

## Boundaries

- **Always:**
  - Keep solid non-trigger shade colliders aligned 1:1 with URP directional shadow casters.
  - Clean up all dynamically allocated runtime materials/meshes in `OnDestroy()`.
  - Unregister static active lists (`ActivePuddles`) in `OnDisable`/`OnDestroy`.
- **Never:**
  - Apply Sunburn damage/stagger to enemies from Solar Flare or Bronze Mirrors (player-only Sunburn rule).
  - Leave `CapsuleCollider` on any flattened `PrimitiveType.Cylinder`.

## Success Criteria

- [x] All 6 environmental mechanics (including Zone 6's `SolarAlignmentAltar` 3-Mirror Ritual) work cleanly across `Stage2_SunburnGym.unity` and `Stage2_SunburnRidge.unity`.
- [x] Visual shadows from canopies, arches, pavilions, KayKit pillars, boulders, and rotating sundials align 1:1 with `SunExposureSensor`.
- [x] `ThrowingKunaiProjectile` reliably breaks `WaterJarInteractable` and releases `CanopyRopeAnchor` at `10–16m`.
- [x] 100% of `SunburnEnvMechanicsPlayModeTests` (5/5) + live Stage 2 integration tests pass with zero console errors or leaked runtime assets.

## Out of Scope (Deferred)

- Destructible Mirror Pillars for Boss Phase II (`sunburn-boss-arena` V2).
- Physics cloth simulation (`UnityEngine.Cloth`) — V1 uses lightweight vertex wind sway for 60 FPS determinism.
