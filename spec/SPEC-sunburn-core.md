# Spec: Sunburn Core (`sunburn-core`) — V1

Status: **Implemented, Hardened & Verified** (`SunburnCorePlayModeTests` 7/7 + Live Stage 2 Shade & Death Tests in `SunburnEncountersAndLootPlayModeTests`, Full Suite **106/106 PlayMode** & **6/6 EditMode**)

## Objective

Implement the **player-only Sunburn (Liệt Nhật)** combat-integrated heat mechanic, studio-grade diegetic feedback, jump/locomotion physics reliability, and universal player death flow in ZENITH. Unlike passive survival HP drain, Sunburn turns **sunlight vs. shade positioning** into a high-skill risk–reward layer fused directly with ZENITH's Parry, Sifu Avoid, Structure, and Consumables loop:

- Standing in direct sunlight accumulates `Sunburn` (`0 → 100`); stepping into **any real visual shadow** immediately halts heat buildup & HP burn, extinguishes burning VFX, emits a jade cool-steam relief burst, and cools rapidly (`-22/s`, or `-40.7/s` while recovering from *Sunburned*).
- **50–99 (*Scorched Edge / Dương Khí Bùng Phát*):** rewards aggressive play with `+15%` melee/skill damage (`+25%` with *Solar Crown Ring T1*) and `+10%` posture-break damage (`+20%` with *Solar Crown Ring T1*), at the cost of `-50%` Structure recovery rate and `+8` Sunburn on passive held Block in sunlight.
- **100 (*Sunburned / Cháy Nắng*, `4.0s` / `2.5s` with *Solar Crown Ring T2*):** locks Structure recovery and applies non-lethal `4 HP/s` heat burn (floors at `1 HP`, never instant-kills) **STRICTLY while standing in direct sunlight (`IsExposedToSun == true`)** — entering shade immediately halts HP loss and rapidly clears *Sunburned*.
- **Skill Expression:** Perfect Parry and Sifu Avoid in sunlight immediately cool `-15` Sunburn (`-25` with *Jade Sun Fan T1*) and pause heat gain for `1.5s` (`2.2s` with *Jade Sun Fan T1*).
- **Zero Impact on Existing Non-Sunburn Scenes:** Inactive in scenes without `PlayerSunburnController` (`ZenithUnity`, `Stage1_MountainForest`, `LavaBossArena`), preserving 100% baseline `1.0×` combat numbers.
- **Universal Death & Jump Reliability:** Player death outside `LavaBossArena` cleanly collapses the character (never freezes upright in `Hit_F`) and triggers the Ink & Ember `PlayerDeathOverlayUI` (*Retry / Return to Dojo / Main Menu*); airborne jumps zero `CharacterController.stepOffset` and cancel upward velocity on `CollisionFlags.Above` so jumping NEVER steps on invisible air or hovers against canopies.

## Tech Stack

- **Engine:** Unity `6000.6.7f1` (URP `17.6.0`), C# (`Zenith.Runtime.asmdef`)
- **Dependencies:** `UnityEngine`, `UnityEngine.UI`, `Unity.TextMeshPro`, `Unity.InputSystem` (`1.20.1`) — zero new external packages
- **Procedural Studio VFX:** Custom soft-radial Gaussian ember & wispy Perlin thermal-shimmer textures generated on startup (`URP/Particles/Unlit` additive/alpha blending — zero blocky default quads!) + edge-only procedural frame vignette in `ZenithGameplayHUD`

## Commands

```powershell
# Run EditMode tests (6/6)
& "C:\Program Files\Unity\Hub\Editor\6000.6.7f1\Editor\Unity.exe" -batchmode -nographics -projectPath "C:\Users\khang\OneDrive\Desktop\Zenith" -runTests -testPlatform EditMode -testResults "Logs\editmode-results.xml" -logFile "Logs\editmode.log"

# Run PlayMode tests (filtered to SunburnCore or full 106-test regression suite)
& "C:\Program Files\Unity\Hub\Editor\6000.6.7f1\Editor\Unity.exe" -batchmode -nographics -projectPath "C:\Users\khang\OneDrive\Desktop\Zenith" -runTests -testPlatform PlayMode -testFilter "SunburnCorePlayModeTests" -testResults "Logs\playmode-sunburn-core.xml" -logFile "Logs\playmode-sunburn-core.log"
```

## Project Structure

```
Assets/Scripts/Sunburn/
  SunburnTypes.cs              → SunburnTier enum, SolarFlarePhase enum, SunburnConfig struct, SolarFlareBannerBridge
  SunExposureSensor.cs         → Feet-anchored 4-ray sensor (0.025s cadence, 420m range): feet/ground-shadow (+0.22m), waist (+0.90m), chest (+1.35m) toward -sun.forward + vertical overhead shelter (+10.5m); resolves true feet via CharacterController.bounds.min.y
  PlayerSunburnController.cs   → Authoritative 0–100 state machine, instant shade burn-stop & VFX shutoff, 4-layer soft-radial diegetic VFX (ember sparks, mirage wisps, rim PointLight, jade steam), 8-relic passive hooks
Assets/Scripts/Combat/
  PlayerHealth.cs              → Non-lethal burn helper ApplyHeatBurnDamage(float amount, float minFloorHp = 1f) + OnDied event
Assets/Scripts/Player/
  PlayerController.cs          → Opt-in Sunburn combat hooks, HandlePlayerDied + smooth procedural death collapse, MoveCharacter ceiling clamp (CollisionFlags.Above), airborne stepOffset=0 anti-air-step guard, -3.5 m/s grounded slope snap
Assets/Scripts/UI/HUD/
  ZenithGameplayHUD.cs         → Thin Ink & Ember Sunburn bar beneath Structure bar, Scorched/Cooled/Sunburned badges, Solar Flare micro-banner, edge-only procedural vignette (immediately clears in shade!)
  PlayerDeathOverlayUI.cs      → Auto-attached Ink & Ember death overlay for non-boss scenes (Retry, Dojo Hub, Main Menu)
Assets/Scripts/UI/Settings/
  LocalizationService.cs       → VI/EN keys for Sunburn HUD, NẮNG/RÂM tags, Solar Flare alerts, Death Overlay, and 8 relics
Assets/Tests/PlayMode/
  SunburnCorePlayModeTests.cs  → 7 core Sunburn unit/PlayMode tests
```

## Public Boundary Contract (Provider API for `sunburn-env-mechanics`, `sunburn-world-map`, `sunburn-encounters-and-loot`)

`PlayerSunburnController` exposes clean, stable boundaries so downstream modules never reach into private fields:

- `float SunburnValue { get; }` (`0..100`), `float SunburnNormalized { get; }` (`0..1`)
- `SunburnTier CurrentTier { get; }` (`Stable`, `ScorchedEdge`, `Sunburned`)
- `bool IsExposedToSun { get; }`, `bool IsCooled { get; }`, `float CooledTimeRemaining { get; }`, `float SunburnedTimeRemaining { get; }`
- `float DamageMultiplier { get; }` (`1.15f` / `1.25f` in `ScorchedEdge`, else `1.0f`)
- `float PostureBreakMultiplier { get; }` (`1.10f` / `1.20f` in `ScorchedEdge`, else `1.0f`)
- `float StructureRecoveryMultiplier { get; }` (`0.0f` in `Sunburned`, `0.5f` in `ScorchedEdge`, else `1.0f`)
- `void ApplyCooling(float amount, float cooledDurationSec = 0f)` — used by Water Jars, Puddles, Herbal Poultice, Focus Tea
- `void AddDirectHeat(float amount)` — used by focused Bronze Mirror beams / hazard zones
- `void SetExternalExposureMultiplier(string sourceId, float multiplier)` / `ClearExternalExposureMultiplier(string sourceId)` — used by `SolarFlareController` (`×2.5`) and high-noon hotspots
- `void RegisterShadeVolume(object token)` / `UnregisterShadeVolume(object token)` — optional explicit shade override
- Events: `event Action<SunburnTier, SunburnTier> OnTierChanged`, `event Action<float> OnSunburnChanged`, `event Action<bool> OnExposureChanged`, `event Action<float> OnCooledApplied`

## Shade Accuracy Invariant (Post-Playtest Hardening)

`ZenithUnity`'s Player rig places `transform.position` at waist height (`CharacterController.center = (0, 0.05, 0)`, `height = 2.0` → feet at `pos.y - 0.95m`). Casting a single ray from `transform.position + 1.20m` previously fired from `2.15m` above the ground (above the character's head!), causing the front half of every visual ground shadow to report direct sunlight.

`SunExposureSensor` now enforces the **Feet-Anchored 4-Ray Shade Contract**:
1. Computes exact ground contact `feetY = cachedController != null && cachedController.enabled ? cachedController.bounds.min.y : transform.position.y`.
2. Samples `40Hz` (`sampleInterval = 0.025s`) up to `maxRayDistance = 420m` (catching distant desert canyon rim shadows).
3. Casts toward `-sun.transform.forward` from **feet/ground-shadow (`feetY + 0.22m`, ignoring `TerrainCollider` hits `< 0.45m`)**, **waist (`feetY + 0.90m`)**, and **chest (`feetY + 1.35m`)**, plus **direct overhead shelter (`Vector3.up`, `10.5m`)**.
4. If **any** of the 4 probes hits a non-player, non-trigger shade blocker, `IsExposedToSun` immediately flips to `false`, HP burn halts on that frame, fire embers & edge vignette extinguish immediately, and a jade cooling steam burst plays.

## Testing Strategy

- **Framework:** NUnit via Unity Test Framework (`Zenith.PlayModeTests.asmdef`)
- **Tests in `SunburnCorePlayModeTests.cs` (7/7):**
  1. `SunExposureSensor` detects direct sun vs. overhead roof/canopy blocker via DirectionalLight raycast (including dynamic rotated blocker).
  2. Sunburn accumulation in sun (`+6/s`), cooling in shade (`-22/s`), and external multiplier scaling (`×2.5`).
  3. `ScorchedEdge` (`50–99`) grants exact `DamageMultiplier = 1.15f`, `PostureBreakMultiplier = 1.10f`, `StructureRecoveryMultiplier = 0.50f`.
  4. `Sunburned` (`100`) locks Structure recovery (`0f`), burns at `4 HP/s` while exposed, never kills below `1 HP`, lasts `4.0s`, and cools down cleanly on exit.
  5. Perfect Parry & Sifu Avoid reduce Sunburn by `15` and pause accumulation for `1.5s`; passive Block in sunlight adds `+8` Sunburn.
  6. Consumables: `[1] Herbal Poultice` cools `-35`, `[2] Focus Tea` grants `5s` Cooled immunity, `[3] Iron Skin Tonic` pauses solar gain during its `1.5s` duration.
  7. `ZenithGameplayHUD` hides Sunburn bar when no `PlayerSunburnController` is present, and shows & updates live fill/color/badges when active.
- **Additional Live Hardening Tests (`SunburnEncountersAndLootPlayModeTests.cs`):**
  8. `Sunburned_SteppingUnderOverheadShade_ImmediatelyStopsHpBurnAndCoolsDown`
  9. `Stage2Live_EveryZoneShadeSpot_ImmediatelyStopsBurnAndCoolsWithZeroHpLoss` (11 live shade probes across Zones 1–6 including pergola ground-shadow far edges & Zone 6 rotating gnomon blade)
  10. `PlayerDeath_OutsideBossArena_CollapsesPlayerAndShowsDeathOverlayUI`
  11. `Stage2Live_Zone6ThienDinh_WalkableWithoutInvisibleWalls_AndJumpNeverStepsOnAir` (verifies `stepOffset == 0` in air & exact landing elevation)

## Boundaries

- **Always:**
  - Keep Sunburn strictly player-only (never attach to `DesertEnemyController`, `SparringEnemy`, `DummyEnemy`, or `LavaBossController`).
  - Keep baseline multipliers `1.0f` whenever `PlayerSunburnController` is absent or disabled.
  - Anchor `SunExposureSensor` rays to `CharacterController.bounds.min.y` (never assume `transform.position.y` is feet!).
  - Zero `CharacterController.stepOffset` while airborne and cancel upward velocity on `CollisionFlags.Above`.
- **Never:**
  - Burn Player HP or render burning embers/vignette while `!IsExposedToSun`.
  - Delete or weaken existing PlayMode tests or modify `Packages/manifest.json`.
  - Break the 1-voice `PlayCritCounter()` audio contract or 26-clip audio bank.

## Success Criteria

- [x] `SunExposureSensor` accurately differentiates Sun vs. Shade across all 11 live Stage 2 shadow zones using feet-anchored 4-ray sampling (`0.025s`, `420m`), matching real URP directional shadows 1:1.
- [x] Stepping into shade while `Sunburned (100%)` immediately halts HP burn (`0` HP lost), snuffs out ember/vignette VFX, triggers jade cooling steam, and clears `Sunburned` rapidly.
- [x] Player death collapses smoothly outside `LavaBossArena` and displays `PlayerDeathOverlayUI` (*Retry / Dojo / Main Menu*).
- [x] Jumping zeroes airborne `stepOffset` and clamps ceiling collisions so Player never steps on air or hovers under roofs.
- [x] Sunburn Relics (`jade_sun_fan` & `solar_crown_ring`) integrated seamlessly into `PlayerSunburnController` (upgraded from V2 backlog into V1 Shipped).
- [x] **106/106 PlayMode** and **6/6 EditMode** tests pass with zero compile errors or regressions.
