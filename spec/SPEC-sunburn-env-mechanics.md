# Spec: Sunburn Environmental Mechanics (`sunburn-env-mechanics`) — V1

Status: **Implemented & Verified** (`SunburnEnvMechanicsPlayModeTests` 5/5)

## Objective

Build the interactive sun-and-shade world systems that turn **Stage 2: Xích Nhật Cốc** into a dynamic martial-arts playground around `sunburn-core`:

1. **`SolarFlareController` (Đợt Nắng Thiêu):** Periodic high-noon surge (`28s` cycle: `19s` calm → `3s` audio/visual telegraph with sun intensity & god-ray boost → `6s` active flare applying `×2.5` exposure multiplier via `PlayerSunburnController.SetExternalExposureMultiplier`).
2. **`SunShadeCanopy` + `CanopyRopeAnchor` (Rèm Bóng Râm):** Overhead cloth shade canopies that cast real shadow colliders on `ShadeCaster` layer. Support **rolled-up suspended state** released cleanly when hit by a `ThrowingKunaiProjectile` `[4]` or melee/skill strike (`IDamageable`), smoothly unfurling a wide `4.5m × 4.5m` shade canopy with wind sway & cloth VFX.
3. **`WaterJarInteractable` + `CooledPuddle` (Lu Nước Cổ):** Sculpted clay water jars breakable by melee attack, skill, or `ThrowingKunaiProjectile` `[4]`. Breaking spawns a splash VFX and an `8.0s` `CooledPuddle` (`radius 2.8m`) that immediately cools `-50` Sunburn + applies `4.0s` *Cooled* immunity on contact, AND amplifies **Thunder Ring Tier 2 (`ThunderTier2FifthHitShock`)** shockwave radius from `3.2m → 5.4m` with electric arcs when triggered inside/near a wet puddle.
4. **`BronzeSunMirror` + `SunSealGate` (Gương Đồng Cổ):** `[E]`-rotatable bronze mirror (`45°` increments) that projects a visible golden sunbeam ray (only when mirror itself is in direct sunlight!). Aligning the beam onto a `SunSealReceiver` for `1.2s` burns away dried bramble/seal barriers and unlocks shortcut gates or hidden treasure alcoves.
5. **`SundialGnomonRotator` (Kim Nhật Quỹ):** Smoothly rotating monumental sundial gnomon in Zone 6 (or directional shadow blade) casting a live moving shadow sweep across the circular arena, directly tracked by `SunExposureSensor` with zero baked trigger hacks.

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
  SolarFlareController.cs      → Periodic 28s Solar Flare cycle, telegraph/active URP light + SolarFlareBannerBridge HUD signal
  SunShadeCanopy.cs            → Deployed / rolled-up shade canopy with BuildForEditor() persistent geometry support
  CanopyRopeAnchor.cs          → Standalone MonoBehaviour (IDamageable) hit by Kunai [4] or melee to unfurl SunShadeCanopy (split into own file for Unity scene serialization)
  WaterJarInteractable.cs      → Breakable clay jar (IDamageable) with BuildForEditor() spawning CooledPuddle + splash audio
  CooledPuddle.cs              → 8s cooling zone (-50 Sunburn, 4s Cooled buff) + Thunder Ring Tier 2 wet-area boost registry (3.2m -> 5.4m)
  BronzeSunMirror.cs           → [E]-rotatable mirror + live sunbeam LineRenderer (ignores PlayerController capsule so player never blocks own beam)
  SunSealGate.cs               → Standalone MonoBehaviour solar-sealed stone barrier unlocked after 1.2s sunbeam charge (split into own file for Unity scene serialization)
  SundialGnomonRotator.cs      → Deterministic rotating shadow-casting sundial arm & landmark obelisk for Zone 5 Wind Tower & Zone 6 Sundial Arena
Assets/Tests/PlayMode/
  SunburnEnvMechanicsPlayModeTests.cs → 5 PlayMode tests covering all 5 environmental mechanics end-to-end
```

## Interface Contracts

- `CanopyRopeAnchor` and `WaterJarInteractable` implement existing `IDamageable` so BOTH melee strikes AND `ThrowingKunaiProjectile` trigger them automatically with zero special-case raycast hacks in combat code.
- `CooledPuddle.TryGetWetShockwaveBonus(Vector3 origin, float baseRadius, out float boostedRadius)` allows `PlayerController.TriggerThunderShockwave` to cleanly amplify radius (`3.2m → 5.4m`) when wet.
- `SolarFlareController` exposes `FlarePhase` (`Calm`, `Telegraph`, `Active`), `PhaseTimeRemaining`, `CurrentMultiplier`, and `event Action<FlarePhase> OnPhaseChanged` so `ZenithGameplayHUD` can show a sleek top-center micro-telegraph (`LIỆT NHẬT SẮP ĐẾN` / `SOLAR FLARE INCOMING`) during the `3s` warning without cluttering play.

## Code Style

Same ZENITH C# standards: self-contained procedural geometry fallbacks (like `LootChest.cs` & `ThrowingKunaiProjectile.cs`) so every prop works cleanly out-of-the-box in tests AND accepts pluggable art prefab overrides in scenes; track and destroy runtime materials/meshes in `OnDestroy()`.

## Testing Strategy

- **PlayMode Tests (`SunburnEnvMechanicsPlayModeTests.cs`):**
  1. `SolarFlareController` transitions `Calm → Telegraph → Active → Calm`, applies `×2.5` exposure multiplier during `Active`, and restores `×1.0` in `Calm`.
  2. `ThrowingKunaiProjectile` hitting `CanopyRopeAnchor` unfurls `SunShadeCanopy`, transitioning a sunlit player standing beneath from `IsExposedToSun == true` to `false`.
  3. Breaking `WaterJarInteractable` via `TakeHit` or `ThrowingKunaiProjectile` spawns `CooledPuddle`; stepping inside immediately cools Sunburn by `>= 50` and activates `IsCooled` for `4.0s`, and `CooledPuddle.TryGetWetShockwaveBonus` boosts radius to `5.4m`.
  4. Rotating `BronzeSunMirror` via `RotateStep()` aims sunbeam at `SunSealGate`; holding beam `1.2s` opens the gate and disables its blocker collider.
  5. `SundialGnomonRotator` rotates deterministically and sweeps real shade across a stationary player's `SunExposureSensor`.

## Boundaries

- **Always:**
  - Ensure all shade-casting colliders use solid non-trigger colliders visible to `SunExposureSensor`'s `shadeCasterMask` AND cast real URP directional shadows so visuals match gameplay 1:1.
  - Clean up all dynamically allocated runtime materials/meshes in `OnDestroy()`.
  - Support VI/EN world-space interact prompts (`[E] Xoay gương đồng` / `[E] Rotate Bronze Mirror`) respecting `KeybindRebindService`.
- **Ask first:**
  - Changing `ThrowingKunaiProjectile`'s enemy damage or ballistics constants.
- **Never:**
  - Apply Sunburn damage/stagger to enemies from Solar Flare or Bronze Mirrors (player-only Sunburn rule).
  - Leak static active-puddle/canopy lists across scene unloads (`OnDisable`/`OnDestroy` must always unregister).

## Success Criteria

- [x] All 5 environmental mechanics work cleanly both standalone in `Stage2_SunburnGym.unity` and placed across `Stage2_SunburnRidge.unity` (with persistent Editor-built visuals & colliders).
- [x] Visual shadows from `SunShadeCanopy` and `SundialGnomonRotator` align 1:1 with `SunExposureSensor` detection.
- [x] `ThrowingKunaiProjectile` reliably breaks `WaterJarInteractable` and releases `CanopyRopeAnchor` at `10–16m`.
- [x] 100% of `SunburnEnvMechanicsPlayModeTests` (5/5) pass with zero console errors or leaked runtime assets.

## Out of Scope (Deferred)

- Destructible Mirror Pillars for Boss Phase II (`sunburn-boss-arena` V2).
- Physics cloth simulation (`UnityEngine.Cloth`) — V1 uses lightweight shader/vertex wind sway for 60 FPS determinism.
