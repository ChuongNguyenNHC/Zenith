# Spec: Sunburn Core (`sunburn-core`) — V1

Status: **Implemented & Verified** (`SunburnCorePlayModeTests` 7/7, Full Regression 97/97)

## Objective

Implement the **player-only Sunburn (Liệt Nhật)** combat-integrated heat mechanic in ZENITH. Unlike passive survival HP drain, Sunburn turns **sunlight vs. shade positioning** into a high-skill risk–reward layer fused directly with ZENITH's Parry, Sifu Avoid, Structure, and Consumables loop:

- Standing in direct sunlight accumulates `Sunburn` (`0 → 100`); entering real shadow cools rapidly (`-22/s`).
- **50–99 (*Scorched Edge / Dương Khí Bùng Phát*):** rewards aggressive play with `+15%` melee/skill damage and `+10%` posture-break damage, at the cost of `-50%` Structure recovery rate and `+8` Sunburn on passive held Block in sunlight.
- **100 (*Sunburned / Cháy Nắng*, 4.0s):** locks Structure recovery and applies non-lethal `4 HP/s` heat burn (floors at `1 HP`, never instant-kills), forcing immediate dodge-to-shade, water cooling, or Iron Skin Tonic usage.
- **Skill Expression:** Perfect Parry and Sifu Avoid in sunlight immediately cool `-15` Sunburn and pause heat gain for `1.5s`.
- **Zero Impact on Existing Scenes:** Inactive in scenes without a `SunburnZoneProfile` / `PlayerSunburnController` opt-in (or cleanly dormant when `enabled == false` / no active sun profile), preserving 100% baseline combat numbers in `ZenithUnity`, `Stage1_MountainForest`, and `LavaBossArena`.

## Tech Stack

- **Engine:** Unity `6000.6.7f1` (URP `17.6.0`), C# (`Zenith.Runtime.asmdef`)
- **Dependencies:** `UnityEngine`, `UnityEngine.UI`, `Unity.TextMeshPro`, `Unity.InputSystem` (`1.20.1`) — zero new external packages
- **Existing Shaders Reused:** `Assets/VFX/Shaders/Zenith_VFX_HeatHaze.shader`, `Zenith_VFX_ErosionFire.shader`

## Commands

```powershell
# Run EditMode tests
& "C:\Program Files\Unity\Hub\Editor\6000.6.7f1\Editor\Unity.exe" -batchmode -nographics -projectPath "C:\Users\khang\OneDrive\Desktop\Zenith" -runTests -testPlatform EditMode -testResults "Logs\editmode-results.xml" -logFile "Logs\editmode.log"

# Run PlayMode tests (filtered to SunburnCore or full regression suite)
& "C:\Program Files\Unity\Hub\Editor\6000.6.7f1\Editor\Unity.exe" -batchmode -nographics -projectPath "C:\Users\khang\OneDrive\Desktop\Zenith" -runTests -testPlatform PlayMode -testFilter "SunburnCorePlayModeTests" -testResults "Logs\playmode-sunburn-core.xml" -logFile "Logs\playmode-sunburn-core.log"
```

## Project Structure

```
Assets/Scripts/Sunburn/
  SunburnTypes.cs              → SunburnTier enum, SolarFlarePhase enum, SunburnConfig struct, SolarFlareBannerBridge (zero-cycle HUD bridge)
  SunExposureSensor.cs         → Raycast opposite DirectionalLight.forward at 0.1s cadence + hotspot multiplier (Unity 6.6 FindObjectsByType clean)
  PlayerSunburnController.cs   → Authoritative 0–100 state machine, Parry/Avoid/Block/Item hooks, Cooled buff, diegetic heat/steam VFX
Assets/Scripts/Combat/
  PlayerHealth.cs              → Non-lethal burn helper ApplyHeatBurnDamage(float amount, float minFloorHp = 1f)
Assets/Scripts/Player/
  PlayerController.cs          → Minimal optional hooks (DamageMultiplier, PostureBreakMultiplier, StructureRecoveryMultiplier, Block/Parry/Avoid/Item callbacks)
Assets/Scripts/UI/HUD/
  ZenithGameplayHUD.cs         → Thin Ink & Ember Sunburn bar beneath Structure bar (auto-hidden when inactive) + Scorched/Cooled/Sunburned badges + Solar Flare banner & subtle lens pulse
Assets/Scripts/UI/Settings/
  LocalizationService.cs       → VI/EN localization keys for Sunburn HUD, NẮNG/RÂM status tags & Solar Flare alerts (no missing TMP Unicode glyphs)
Assets/Tests/PlayMode/
  SunburnCorePlayModeTests.cs  → 7 PlayMode tests verifying sensor, states, combat hooks, consumables, HUD, and zero baseline drift in ZenithUnity
```

## Public Boundary Contract (Provider API for `sunburn-env-mechanics` & `sunburn-world-map`)

`PlayerSunburnController` exposes clean, stable boundaries so downstream modules never reach into private fields:

- `float SunburnValue { get; }` (`0..100`), `float SunburnNormalized { get; }` (`0..1`)
- `SunburnTier CurrentTier { get; }` (`Stable`, `ScorchedEdge`, `Sunburned`)
- `bool IsExposedToSun { get; }`, `bool IsCooled { get; }`, `float CooledTimeRemaining { get; }`, `float SunburnedTimeRemaining { get; }`
- `float DamageMultiplier { get; }` (`1.15f` in `ScorchedEdge`, else `1.0f`)
- `float PostureBreakMultiplier { get; }` (`1.10f` in `ScorchedEdge`, else `1.0f`)
- `float StructureRecoveryMultiplier { get; }` (`0.0f` in `Sunburned`, `0.5f` in `ScorchedEdge`, else `1.0f`)
- `void ApplyCooling(float amount, float cooledDurationSec = 0f)` — used by Water Jars, Puddles, Herbal Poultice, Focus Tea
- `void AddDirectHeat(float amount)` — used by focused Bronze Mirror beams / hazard zones
- `void SetExternalExposureMultiplier(string sourceId, float multiplier)` / `ClearExternalExposureMultiplier(string sourceId)` — used by `SolarFlareController` (`×2.5`) and high-noon God Ray hotspots (`×2.33`)
- `void RegisterShadeVolume(object token)` / `UnregisterShadeVolume(object token)` — optional explicit shade override (e.g., dense smoke/water refuge)
- Events: `event Action<SunburnTier, SunburnTier> OnTierChanged`, `event Action<float> OnSunburnChanged`, `event Action<bool> OnExposureChanged`

## Code Style

Follow ZENITH C# conventions (`sealed class`, PascalCase public properties/methods, camelCase `[SerializeField] private` fields, zero per-frame allocations in `Update()`, `FindAnyObjectByType` / `FindObjectsByType(..., FindObjectsSortMode.None)` for Unity 6 compatibility):

```csharp
public sealed class SunExposureSensor : MonoBehaviour
{
    [SerializeField] private LayerMask shadeCasterMask = ~0;
    [SerializeField] private float sampleInterval = 0.10f;
    [SerializeField] private float chestOffsetY = 1.20f;
    [SerializeField] private float maxRayDistance = 120f;

    public bool IsExposedToSun { get; private set; }
}
```

## Testing Strategy

- **Framework:** NUnit via Unity Test Framework (`Zenith.PlayModeTests.asmdef`)
- **Tests in `SunburnCorePlayModeTests.cs`:**
  1. `SunExposureSensor` detects direct sun vs. overhead roof/canopy blocker via DirectionalLight raycast (including dynamic rotated blocker).
  2. Sunburn accumulation in sun (`+6/s`), cooling in shade (`-22/s`), and external multiplier scaling (`×2.5`).
  3. `ScorchedEdge` (`50–99`) grants exact `DamageMultiplier = 1.15f`, `PostureBreakMultiplier = 1.10f`, `StructureRecoveryMultiplier = 0.50f`.
  4. `Sunburned` (`100`) locks Structure recovery (`0f`), burns at `4 HP/s`, never kills below `1 HP`, lasts `4.0s`, and cools down cleanly on exit.
  5. Perfect Parry & Sifu Avoid reduce Sunburn by `15` and pause accumulation for `1.5s`; passive Block in sunlight adds `+8` Sunburn.
  6. Consumables: `[1] Herbal Poultice` cools `-35`, `[2] Focus Tea` grants `5s` Cooled immunity, `[3] Iron Skin Tonic` pauses solar gain during its `1.5s` duration.
  7. `ZenithGameplayHUD` hides Sunburn bar when no `PlayerSunburnController` is present, and shows & updates live fill/color/badges when active.
  8. **Regression proof:** Existing 84 PlayMode tests pass unchanged (baseline multipliers stay `1.0f` when Sunburn is absent).

## Boundaries

- **Always:**
  - Keep Sunburn strictly player-only (never attach to `SparringEnemy`, `DummyEnemy`, or `LavaBossController`).
  - Keep baseline multipliers `1.0f` whenever `PlayerSunburnController` is absent or disabled.
  - Use `FindObjectsByType(..., FindObjectsSortMode.None)` (Unity 6.6 compliant, zero obsolete warnings).
  - Run `SunburnCorePlayModeTests` + existing PlayMode suite to confirm zero regressions.
- **Ask first:**
  - Installing new UPM packages into `Packages/manifest.json`.
  - Modifying existing scenes (`ZenithUnity.unity`, `Stage1_MountainForest.unity`, `LavaBossArena.unity`).
- **Never:**
  - Delete or weaken existing PlayMode tests.
  - Add enemy Sunburn/Heatstroke mechanics.
  - Break the 1-voice `PlayCritCounter()` audio contract or 26-clip audio bank.

## Success Criteria

- [x] `SunExposureSensor` accurately differentiates Sun vs. Shade using a single raycast opposite `DirectionalLight.transform.forward` sampled every `0.10s` (ignoring player's own colliders & triggers).
- [x] All 3 tiers (`Stable`, `ScorchedEdge`, `Sunburned`) transition with exact specified multipliers, burn floor (`>= 1 HP`), and timers.
- [x] Parry (`-15` + `1.5s` pause), Avoid (`-15` + `1.5s` pause), passive Block in sun (`+8`), and Consumables `[1–3]` all operate deterministically.
- [x] Minimal Ink & Ember Sunburn HUD bar renders smoothly under Structure bar without crowding center screen, supports VI/EN switching (clean `NẮNG`/`RÂM` text without missing TMP glyphs), and remains completely hidden in non-Sunburn scenes.
- [x] 100% of `SunburnCorePlayModeTests` (7/7) and existing 84 ZENITH PlayMode tests (97/97 total) pass with zero compile errors.

## Out of Scope (Deferred)

- Enemy Sunburn / Heatstroke (explicitly cut by user).
- Sunburn-specific accessories (*Cool Jade Fan*, *Solar Ring*) — V2.
- Custom full-screen shader pass for heat distortion — V1 reuses existing `Zenith_VFX_HeatHaze` + URP lens pulse vignette.

## Open Questions

None — approved under `/goal` with user's explicit player-only constraint.
