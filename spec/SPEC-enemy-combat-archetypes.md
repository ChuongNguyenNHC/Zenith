# Spec Delta: Distinct Enemy Weapons, Skills & Archetype Mechanics (`enemy-combat-archetypes`)

Status: implemented (verified — EditMode 6/6, PlayMode 127/127 incl. EnemyCombatArchetypesPlayModeTests 10/10, real Unity visual captures inspected)

> Extends shipped [SPEC-sunburn-encounters-and-loot.md](SPEC-sunburn-encounters-and-loot.md) and [capability-map.md](capability-map.md).

## Objective

Redesign all regular enemy archetypes so players can **instantly recognize every enemy class at a glance** by their **3D hand-held weapon, stance/silhouette, weapon trail VFX, signature active skill, and combat reaction mechanic** — transforming fights from generic shared punches into distinct tactical martial-arts matchups.

### Design Pillar: Immediate Visual & Mechanical Readability
Every enemy family is differentiated along **five concrete axes**:
1. **3D Weapon Mounted to Humanoid Hand Bones** (reusing crisp stylized FBX meshes already in `Assets/MapAssets/KayKit Dungeon Pack 1.0/Models/fbx/` upgraded to URP Lit with bespoke Ink & Ember emissive accents).
2. **Signature Active Skill** (real 3D projectile / blade-wave / expanding ground shockwave with unique audio & VFX — not just basic melee swings).
3. **Signature Defensive / Reactive Mechanic** (`Shadow Backstep`, `Active Blade Guard + Riposte`, `Hyper-Armor + Shade-Shove`).
4. **Distinct Melee Combo Cadence & Attack Heights** (High/Mid vs Low Sweep vs Guard-Crush Heavy).
5. **Clear Player Counterplay** rewarding Parry, High/Low Avoid, Step-Dodge, Heavy Skills, Kunai, and Shade management.

## Assumptions Surfaced Before Implementation

1. **Stage Coverage:** Applies cleanly across all 3 Stage 1 families (`ForestScout`, `ForestSwordsman`, `ForestBrute`) and shares the exact same architecture automatically with their Stage 2 variants (`DuneAssassin`, `SunDuelist`, `SolarEnforcer`). Final Boss (`LavaBossController` / Nham Ma) is unchanged.
2. **Zero External Asset Downloads:** Uses existing 3D weapon FBX meshes in `Assets/MapAssets/KayKit Dungeon Pack 1.0/Models/fbx/` (`dagger_rare.fbx`, `sword_rare.fbx`, `axeDouble_rare.fbx`, `hammer_rare.fbx`) and existing 18 Humanoid martial-arts `.anim` clips in `Assets/Animators/AttackVariants/FreeFighterAnimations/Animations/`.
3. **Player-Only Sunburn Preserved:** Enemies strictly never suffer Sunburn. Instead, their weapons and skills challenge the player's shade cover (e.g., Enforcer Shade-Breaker Slam shoves you into sunlight; Assassin Kunai Fan pressures you while hiding under canopy).
4. **3-Tier Telegraph Visual Language:**
   - **Normal High/Mid (Amber-Orange glint `#FF8A2B`):** Counter with Parry, Duck/Side Avoid, or Step-Dodge.
   - **Low Sweep (Crimson-Magenta glint `#FF1C52`):** Counter with Parry, Hop Avoid, or Step-Dodge (punishes Duck Avoid).
   - **Signature Skill / Hyper-Armor Guard-Crush (Burning Red-Gold ring + glowing weapon edge `#FF3818` / `#FFB830`):** Uninterruptible by light attacks; requires Parry, Avoid, Step-Dodge, or Heavy Skill / Kunai interrupt.
5. **Backwards Compatibility:** Preserves `IDamageable`, `IBossDamageable`, `IEnemyAttackSource`, `IAccessoryStatusTarget`, `SetForcedAttackHeight(...)`, and `EncounterZoneController` Attack Token contracts so all existing automated tests stay green.

## Side-by-Side Enemy Archetype Differentiation Matrix

| Axis | Family 1: **Thích Khách / Ảnh Khách** (`ForestScout` / `DuneAssassin`) | Family 2: **Kiếm Khách / Võ Sĩ** (`ForestSwordsman` / `SunDuelist`) | Family 3: **Lực Sĩ / Hộ Pháp Tinh Anh** (`ForestBrute` / `SolarEnforcer`) |
|---|---|---|---|
| **Character Rig & Scale** | `RiggedNinja.fbx` (`1.00×`), agile low stance, `4.1–4.3 m/s` | `RiggedEne2.fbx` (`1.04×`), upright martial stance, `3.2–3.3 m/s` | `Enemy3F.fbx` (`1.15×`), towering heavy build, `2.6–2.65 m/s` |
| **3D Hand-Held Weapon** | **Song Chủy Thủ (Twin Daggers):** `dagger_rare.fbx` mounted in **both** `RightHand` + `LeftHand` (dark steel + jade-silver edge) | **Trường Kiếm (Steel Longsword):** `sword_rare.fbx` mounted in `RightHand` (forged blade + pale gold fuller & crimson pommel wrap) | **Đại Chiến Phủ / Chiến Chùy (Great-Axe / War Hammer):** `axeDouble_rare.fbx` (Stage 1 Brute) / `hammer_rare.fbx` (Stage 2 Enforcer) at `1.35×` scale in `RightHand` with glowing ember runes |
| **Weapon Trail VFX** | Thin fast **jade-silver twin arcs** | Long razor-sharp **ivory-gold sword arc** | Heavy thick **crimson-amber ember sweep** |
| **Signature Active Skill** | **Phi Tiêu Tán Xạ (*Shadow Fan Kunai*):** Throws a 3-kunai spread (`-14°, 0°, +14°`, speed `17 m/s`, real 3D kunai meshes with ember trails) after Backstep or at mid-range (`4.5–9.5m`). **Counter:** Parry deflects safely (builds Structure on nearby foe / cools Sunburn) or Avoid/Step-Dodge! | **Trảm Phong Kiếm Khí (*Crescent Blade Wave*):** Unleashes a glowing horizontal 3D crescent sword-energy projectile (`width 1.6m`, speed `14.5 m/s`, `10m` range) from `3.5–8.0m` or after 3rd combo hit. **Counter:** Timed Parry cancels the wave cleanly, or Side-Avoid / Step-Dodge! | **Chấn Địa Phá Râm (*Seismic Shade-Breaker Slam*):** Raises Great-Axe/Hammer overhead (`0.72s` Hyper-Armor windup with expanding `3.2m` glowing ground danger ring), slams earth triggering a physical shockwave + debris ring that crushes passive Block and blasts the player **`16.0` knockback** out of shade! |
| **Signature Passive / Reaction Mechanic** | **Ảnh Bộ Né Lùi (*Shadow Backstep*):** After absorbing **2 consecutive light hits** (not Guard-Broken), leaps backward `3.2m` leaving an ink-smoke afterimage (`4.5s` cooldown) and immediately threatens *Shadow Fan Kunai* or *Flying Lunge*. | **Kiếm Thế Phản Đòn (*Active Blade Guard*):** Raises sword horizontally across chest (`1.7s` stance, `5.0s` cooldown) with metallic glint. Light hits spark on the blade (`30%` HP dmg); on the **2nd light hit into Guard**, executes an instant **Sword Thrust Riposte** (`5 inch punch` lunge). **Heavy attacks, Skills, or Kunai shatter Guard immediately (`+38` Structure)!** | **Bá Thể Tụ Lực (*Hyper-Armor*):** Immune to light-attack flinch during Heavy / Skill windups (burning red-gold weapon & torso aura). Parrying or Avoiding the finisher causes a heavy stumble opening a **`1.5s` Counter-Punish Window** (`+35%` Structure taken). |
| **Melee Moveset (Real `.anim` Clips)** | 1. **Twin Dagger Flurry (2-Hit HighMid→HighMid):** `back fist` (`0.32s`) → `elbow chop` (`0.25s`)<br>2. **Ankle Trip Mixup (HighMid→Low):** `knee strike` (`0.35s`) → `front sweep` (`0.42s`, Low)<br>3. **Shadow Lunge Slash (Gap-Closer):** `jumping side kick` (`0.45s`, `3.8m` lunge)<br>4. **Skill:** *Shadow Fan Kunai* (`back fist` throw pose) | 1. **Three-Beat Sword String (3-Hit Delayed Finisher):** `back fist` (`0.36s`) → `spinning elbow` (`0.28s`) → delayed `cressent kick` (`0.48s`)<br>2. **Low Cut → Overhead Cleave (Low→Guard-Crush):** `low kick` (`0.38s`) → `axe kick` (`0.50s`, Guard-Crush)<br>3. **Guard Riposte:** `5 inch punch` (`0.34s` thrust)<br>4. **Skill:** *Crescent Blade Wave* (`webster side kick` / slash release) | 1. **Cleaver Swing → Armored Smash (2-Hit Heavy):** `elbow chop` (`0.46s`) → `charge fist` (`0.60s`, Hyper-Armor + Guard-Crush, `15.5` knockback)<br>2. **Wide Low Sweep (Armored Low):** `front sweep` (`0.56s`, `2.5m` arc, Hyper-Armor)<br>3. **Anti-Flank Uppercut:** `jumping uppercut` (`0.48s`)<br>4. **Skill:** *Seismic Shade-Breaker Slam* (`spinning axe kick` overhead smash + `3.2m` ground ring) |
| **How to Beat Them (Player Tactics)** | Don't mash light attacks blindly into Backstep; Parry/Deflect the Kunai Fan, Hop-Avoid the Ankle Trip, chase down after cooldown. | Watch for horizontal Blade Guard — break it with **Heavy / Martial Skill / Kunai**, Parry the 3-beat delayed finisher & Blade Wave. | Never hold passive Block in shade against Red-Gold slams; **Parry or Avoid** the Hyper-Armor finisher to punish the `1.5s` stagger window! |

## Tech Stack

- Unity `6000.6.7f1` (URP `17.6.0`), C# 9, `EnemyAnimator.controller`, Unity Input System `1.20.1`, Unity Test Framework (NUnit PlayMode & EditMode).

## Commands

```powershell
# Re-wire EnemyAnimator combat states + 3D weapon attachments across Stage 1 & Stage 2
& "C:\Program Files\Unity\Hub\Editor\6000.6.7f1\Editor\Unity.exe" -batchmode -nographics -quit -projectPath "C:\Users\khang\OneDrive\Desktop\Zenith" -executeMethod ZenithEncounterBuilderUtility.UpgradeEnemyAnimatorLocomotion

# Run targeted Enemy Combat Archetype PlayMode tests
& "C:\Program Files\Unity\Hub\Editor\6000.6.7f1\Editor\Unity.exe" -batchmode -nographics -projectPath "C:\Users\khang\OneDrive\Desktop\Zenith" -runTests -testPlatform PlayMode -testFilter "EnemyCombatArchetypesPlayModeTests" -testResults "Logs/test-enemy-archetypes.xml"

# Run full regression suite
& "C:\Program Files\Unity\Hub\Editor\6000.6.7f1\Editor\Unity.exe" -batchmode -nographics -projectPath "C:\Users\khang\OneDrive\Desktop\Zenith" -runTests -testPlatform PlayMode -testResults "Logs/test-playmode-all.xml"
```

## Project Structure

```
Assets/Scripts/Sunburn/Combat/
  EnemyCombatMoveset.cs          → NEW: EnemyMoveStep, EnemyAttackPattern, EnemySkillType, EnemyMovesetCatalog for all 6 archetypes
  EnemyWeaponRig.cs              → NEW: Attaches 3D KayKit weapon meshes to Humanoid hand bones + drives weapon slash TrailRenderer & Hyper-Armor weapon glow
  EnemySkillProjectile.cs        → NEW: Physical 3D projectile for Shadow Fan Kunai & Crescent Blade Wave (supports Player Parry deflection & Avoid/Dodge!)
  EnemyShockwaveRingVFX.cs       → NEW: Expanding ground danger telegraph + seismic impact shockwave ring for Brute/Enforcer Slam
  DesertEnemyArchetype.cs        → Extended with WeaponType, SkillCooldown, Backstep/Guard/HyperArmor flags
  DesertEnemyController.cs       → Multi-hit combo state machine, ActiveGuard + Riposte, Shadow Backstep, Hyper-Armor, & Skill execution
  EncounterZoneController.cs     → Coordinates Attack Tokens so at most 1 Elite executes a Seismic Slam / ranged skill while melee flankers pressure fairly
Assets/Scripts/Combat/
  AttackWarningSignal.cs         → Adds 3rd visual telegraph tier (Burning Red-Gold Hyper-Armor / Skill ring)
Assets/Scripts/Player/
  PlayerController.cs            → Optional `bool isGuardCrush = false` on ReceiveEnemyAttack (+extra Structure shock on passive block)
Assets/Editor/
  ZenithEncounterBuilderUtility.cs → Registers all 13 combat `.anim` clips in `EnemyAnimator.controller` + attaches `EnemyWeaponRig` with URP Lit weapon meshes on all spawned enemies
Assets/Tests/PlayMode/
  EnemyCombatArchetypesPlayModeTests.cs → NEW: Automated verification of weapons, skills, projectiles, guard, backstep, hyper-armor, & telegraphs
```

## Code Style

Allocation-free, data-driven moveset descriptors evaluated cleanly inside `DesertEnemyController`:

```csharp
public enum EnemyWeaponKind { TwinDaggers, SteelSword, HeavyGreatAxe, HeavyWarHammer }
public enum EnemySkillKind  { None, ShadowFanKunai, CrescentBladeWave, SeismicShadeBreakerSlam }

public readonly struct EnemyMoveStep
{
    public readonly string AnimStateName;
    public readonly AttackHeight Height;
    public readonly EnemySkillKind SkillKind;
    public readonly float WindupSec;
    public readonly float ActiveSec;
    public readonly float Damage;
    public readonly float KnockbackForce;
    public readonly float LungeDistance;
    public readonly bool IsHyperArmor;
    public readonly bool IsGuardCrush;
    public readonly float AoeRadius;
}
```

- Zero LINQ or per-frame heap allocations in `Update()`.
- Every 3D weapon spawns via `EnemyWeaponRig` onto `animator.GetBoneTransform(HumanBodyBones.RightHand)` (and `LeftHand` for Twin Daggers) with zero collider interference (`Destroy(collider)` on decorative weapon meshes so they never block player locomotion or `SunExposureSensor`!).

## Testing Strategy

- **Framework:** Unity Test Framework (`NUnit` PlayMode tests in `Assets/Tests/PlayMode/EnemyCombatArchetypesPlayModeTests.cs`).
- **Required Test Cases (10 PlayMode Tests):**
  1. `AllThreeEnemyFamilies_CarryDistinct3DWeapons_OnHumanoidHands` — verifies Twin Daggers (2 hand meshes), Steel Sword (1 hand mesh), and Great-Axe/War Hammer (1 scaled hand mesh) with valid URP Lit materials and zero stray colliders.
  2. `EnemyAnimator_ContainsAllArchetypeMoveStates` — verifies every clip in `EnemyMovesetCatalog` exists in `EnemyAnimator.controller`.
  3. `Scout_BackstepsAfterTwoLightHits_AndFiresShadowFanKunai` — verifies `AIState.Backstep` displacement + spawning 3 physical `EnemySkillProjectile` kunai in fan spread.
  4. `Scout_MultiHitHighToLowMixup_SwitchesAttackHeight` — verifies step 0 `HighMid` → step 1 `Low`.
  5. `Duelist_ActiveBladeGuard_MitigatesLightHits_AndRipostes` — verifies `ActiveGuard` reduces light damage to 30% and triggers `5 inch punch` riposte on the 2nd guarded light hit.
  6. `Duelist_HeavyOrSkillHit_ShattersActiveBladeGuard` — verifies heavy/skill/kunai immediately shatters `ActiveGuard` with `+38` Structure damage.
  7. `Duelist_FiresCrescentBladeWave_AndPlayerCanParryOrAvoidIt` — verifies mid-range `CrescentBladeWave` 3D projectile spawns, travels cleanly, and resolves against Player Parry/Avoid without damaging the player when countered.
  8. `Enforcer_HyperArmor_ResistsLightInterrupt_AndOpensPunishOnParry` — verifies light attacks do not cancel Hyper-Armor windup while Parry staggers and opens the `1.5s` counter window.
  9. `Enforcer_SeismicShadeBreakerSlam_CreatesGroundRingAndShovesOutOfShade` — verifies `SeismicShadeBreakerSlam` creates `3.2m` ground shockwave ring, deals Guard-Crush Structure shock, and applies `16.0` knockback.
  10. `AllSixArchetypes_PreservePlayerOnlySunburn_AndTokenLimits` — verifies `0` Sunburn components on enemies and clean Attack Token release across all new states.

## Boundaries

- **Always:**
  - Keep Sunburn strictly player-only (`0` Sunburn components on any enemy).
  - Strip all colliders from decorative 3D enemy weapons so they never snag player movement or cast false Sunburn shade.
  - Keep `ReceiveEnemyAttack` backwards-compatible via optional default parameters.
  - Release Attack Tokens cleanly on every interrupt/exit state (`Backstep`, `GuardBroken`, `Parried`, `LeashReturn`, `Dead`).
- **Ask First:**
  - Changing player base stats (`PlayerHealth`, Parry/Avoid timing windows) or modifying `LavaBossController` phases.
  - Adding external third-party packs or editing `Packages/manifest.json`.
- **Never:**
  - Add untelegraphed instant hits (`windup < 0.28s`) or unavoidable projectile/melee stun-locks.
  - Weaken or delete existing assertions in `SunburnEncountersAndLootPlayModeTests.cs` or `ZenithPlayModeTests.cs`.

## Success Criteria

- [x] Every enemy family visually carries its signature 3D weapon (`Twin Daggers`, `Steel Sword`, `Great-Axe / War Hammer`) with distinct alpha-fading weapon trail VFX and zero T-pose/sliding (verified on all 23 Stage 1 + 26 Stage 2 enemies + visual captures in `Logs/UI-Polish/Enemies/`).
- [x] Every enemy family executes its signature active skill (`Shadow Fan Kunai` 3-knife spread, `Crescent Blade Wave` 5-segment sword arc, `Seismic Shade-Breaker Slam` 3.2m shockwave ring) with readable telegraphs and fair Parry/Avoid/Dodge counterplay.
- [x] Every enemy family executes its signature combat mechanic (`Shadow Backstep`, `Active Blade Guard + Riposte`, `Hyper-Armor + Shade-Shove`) cleanly in live combat.
- [x] All 10 new `EnemyCombatArchetypesPlayModeTests` pass alongside 100% of targeted PlayMode (`127/127`) and EditMode (`6/6`) suites.

## Out of Scope (Deferred to V2)

- **Dedicated Bow / Crossbow Sniper Archetype:** Deferred so Scouts remain hybrid melee-plus-kunai flankers fitting close-quarters forest clearings.
- **Enemy Disarm / Weapon Pickup Drops:** Deferred to V2.
- **LavaBoss (`Nham Ma`) Redesign:** Already shipped with 2 phases, destructible pillars, grab attack, and 5 cinematics.

## Resolution Summary

All open design questions were approved and implemented verbatim:
1. All 3 weapon families (`Twin Daggers`, `Steel Sword`, `Great-Axe / War Hammer`) mounted onto Humanoid hand bones via `EnemyWeaponRig` with zero weapon colliders across all 49 Stage 1 & Stage 2 enemies.
2. Enforcer Guard-Crush shoves (`isGuardCrush: true` on `PlayerController.ReceiveEnemyAttack`) deal heightened Structure damage (`1.65×`) and pushback against passive Block while remaining cleanly counterable via Parry, Avoid, or Step-Dodge.
3. Verified via `EnemyCombatArchetypesPlayModeTests` (`10/10 PASS`), `Stage1SunburnOptimizationAndSifuUIPlayModeTests` (`6/6 PASS`), full EditMode (`6/6 PASS`), and live PlayMode screenshot captures (`Logs/UI-Polish/Enemies/`).
