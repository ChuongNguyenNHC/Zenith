using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>
/// Full PlayMode verification for spec/SPEC-sunburn-encounters-and-loot.md AND
/// connected multi-stage campaign progression (Dojo <-> Stage 1 -> Stage 1 -> LavaBossArena).
/// </summary>
public sealed class SunburnEncountersAndLootPlayModeTests
{
    private readonly List<GameObject> spawned = new List<GameObject>();

    [SetUp]
    public void SetUp()
    {
        Time.timeScale = 1f;
        PlayerInventoryService.ResetToDefaults(notify: false);
    }

    [TearDown]
    public void TearDown()
    {
        for (int i = 0; i < spawned.Count; i++)
        {
            if (spawned[i] != null) Object.Destroy(spawned[i]);
        }
        spawned.Clear();
        Time.timeScale = 1f;
        PlayerInventoryService.ResetToDefaults(notify: false);
    }

    private GameObject Track(GameObject go)
    {
        spawned.Add(go);
        return go;
    }

    [UnityTest]
    public IEnumerator AllThreeEnemyArchetypes_TakeCombatDamage_BreakGuard_DieDropLoot_AndNeverCarrySunburn()
    {
        // Isolated test platform at y = 320
        var floor = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
        floor.transform.position = new Vector3(0f, 319.5f, 0f);
        floor.transform.localScale = new Vector3(40f, 1f, 40f);

        EnemyArchetypeId[] ids = { EnemyArchetypeId.DuneAssassin, EnemyArchetypeId.SunDuelist, EnemyArchetypeId.SolarEnforcer };
        foreach (var id in ids)
        {
            var go = Track(new GameObject($"TestEnemy_{id}"));
            go.tag = "Enemy";
            go.transform.position = new Vector3((int)id * 4f, 320.1f, 0f);
            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            var enemy = go.AddComponent<DesertEnemyController>();
            enemy.Configure(id, null);

            yield return null;

            // Player-only Sunburn invariant: NO enemy ever has Sunburn components
            Assert.IsNull(go.GetComponent<PlayerSunburnController>(), $"Enemy {id} must NEVER carry PlayerSunburnController.");
            Assert.IsNull(go.GetComponent<SunExposureSensor>(), $"Enemy {id} must NEVER carry SunExposureSensor.");

            float startHp = enemy.HP;
            Assert.Greater(startHp, 100f);

            if (id == EnemyArchetypeId.SolarEnforcer)
            {
                Assert.GreaterOrEqual(enemy.Stats.KnockbackForce, 15.0f, "Solar Enforcer must have heavy Sun-Shove knockback.");
            }

            // Build Structure to Guard Break and verify x1.5 punish multiplier
            enemy.TakeCombatHit(Vector3.forward, 6f, hpDamage: 10f, structureDamage: enemy.MaxStructure + 5f, isHeavy: true, isAvoidCounter: false);
            Assert.IsTrue(enemy.IsGuardBroken, $"Enemy {id} should enter GuardBroken at max structure.");
            Assert.AreEqual(1, enemy.StructureBreakCount);

            float hpBeforePunish = enemy.HP;
            enemy.TakeCombatHit(Vector3.forward, 6f, hpDamage: 20f, structureDamage: 5f, isHeavy: false, isAvoidCounter: false);
            Assert.AreEqual(hpBeforePunish - 30f, enemy.HP, 0.05f, $"GuardBroken enemy {id} must take x1.5 stagger punish damage (20 -> 30).");

            // Kill enemy cleanly and verify tag removal + physical WorldLootPickup drop
            int goldBefore = PlayerInventoryService.Gold;
            enemy.TakeCombatHit(Vector3.forward, 10f, hpDamage: 999f, structureDamage: 10f, isHeavy: true, isAvoidCounter: false);
            yield return null;

            Assert.IsTrue(enemy.IsDead, $"Enemy {id} must die at 0 HP.");
            Assert.AreEqual("Untagged", go.tag, $"Dead enemy {id} must clear Enemy tag so lock-on switches cleanly.");
            Assert.IsTrue(enemy.SpawnedDropsOnDeath, $"Dead enemy {id} must spawn physical loot drops.");

            var pickups = Object.FindObjectsByType<WorldLootPickup>(FindObjectsSortMode.None);
            Assert.GreaterOrEqual(pickups.Length, 1, $"Expected physical WorldLootPickup dropped by {id}.");

            foreach (var p in pickups)
            {
                if (p != null) p.Collect();
            }
            Assert.Greater(PlayerInventoryService.Gold, goldBefore, $"Collecting loot orb from {id} must grant Gold.");
        }
    }

    [UnityTest]
    public IEnumerator EncounterZone_AntiGankTokens_AndCampClearUnsealsChestAndPortal()
    {
        var campGo = Track(new GameObject("TestCamp"));
        var zone = campGo.AddComponent<EncounterZoneController>();
        zone.Configure("test_camp", maxAttackers: 2, staggerSec: 0.75f);

        var chestGo = Track(new GameObject("TestLockedChest"));
        var chest = chestGo.AddComponent<LootChest>();
        chest.Configure("test_camp_chest", "Rương Bị Khóa", ChestTier.Rare, new LootPayload { gold = 500 }, locked: true);
        zone.LinkChestToUnlock(chest);

        var portalGo = Track(new GameObject("TestLockedPortal"));
        var portal = portalGo.AddComponent<StageTransitionPortal>();
        portal.Configure("LavaBossArena", "portalName", "portalSubtitle", "portalChallenge", Color.red, locked: true);
        zone.LinkPortalToUnlock(portal);

        var enemies = new List<DesertEnemyController>();
        for (int i = 0; i < 3; i++)
        {
            var eGo = new GameObject($"CampEnemy_{i}");
            eGo.tag = "Enemy";
            eGo.transform.SetParent(campGo.transform, false);
            eGo.transform.position = new Vector3(i * 3f, 320f, 0f);
            eGo.AddComponent<CharacterController>();
            var e = eGo.AddComponent<DesertEnemyController>();
            e.Configure(EnemyArchetypeId.SunDuelist, zone);
            zone.RegisterEnemy(e);
            enemies.Add(e);
        }

        yield return null;

        Assert.IsTrue(chest.IsLocked, "Camp chest must start locked.");
        Assert.IsTrue(portal.IsLocked, "Camp portal must start locked.");
        Assert.AreEqual(3, zone.AliveEnemyCount);

        // Anti-gank Attack Token pool: 1st succeeds, 2nd blocked within 0.75s stagger window
        Assert.IsTrue(zone.TryAcquireAttackToken(enemies[0]), "1st attacker must acquire token.");
        Assert.IsFalse(zone.TryAcquireAttackToken(enemies[1]), "2nd attacker must be staggered by minAttackStaggerSeconds.");

        yield return new WaitForSeconds(0.80f);
        Assert.IsTrue(zone.TryAcquireAttackToken(enemies[1]), "2nd attacker should acquire token after stagger window.");
        Assert.IsFalse(zone.TryAcquireAttackToken(enemies[2]), "3rd attacker must be blocked by maxSimultaneousAttackers = 2.");

        // Eliminate all 3 enemies -> camp clears, unsealing BOTH locked chest and locked portal!
        for (int i = 0; i < enemies.Count; i++)
        {
            enemies[i].TakeCombatHit(Vector3.forward, 8f, 999f, 20f, true, false);
        }
        yield return null;

        Assert.IsTrue(zone.IsCleared, "Camp must report IsCleared when all squad members die.");
        Assert.AreEqual(0, zone.AliveEnemyCount);
        Assert.IsFalse(chest.IsLocked, "Camp clear must unlock linked LootChest.");
        Assert.IsFalse(portal.IsLocked, "Camp clear must unlock linked StageTransitionPortal.");

        // Cleanup drops
        foreach (var p in Object.FindObjectsByType<WorldLootPickup>(FindObjectsSortMode.None))
            if (p != null) Object.Destroy(p.gameObject);
    }

    [UnityTest]
    public IEnumerator TwoNewSunburnRelics_UnlockScaleAndExecuteAllFourSunburnPassives()
    {
        // Baseline invariants MUST remain untouched!
        Assert.AreEqual(8, PlayerInventoryService.Accessories.Count, "Inventory should contain 6 classic + 2 new Stage 1 Sunburn relics.");
        Assert.AreEqual(2, PlayerInventoryService.OwnedAccessoryCount, "Baseline starts with 2 starter relics owned.");
        Assert.AreEqual(0, PlayerInventoryService.EquippedCount, "Baseline starts with 0 equipped relics.");
        Assert.IsFalse(PlayerInventoryService.GetCombatModifiers().HasAnyBonus, "Baseline combat modifiers must stay unbuffed.");

        // Isolated sun test rig
        var sunGo = Track(new GameObject("TestSun"));
        sunGo.transform.rotation = Quaternion.Euler(65f, 20f, 0f);
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;

        var playerGo = Track(new GameObject("TestPlayerSunburn"));
        playerGo.tag = "Player";
        playerGo.transform.position = new Vector3(0f, 340f, 0f);
        var health = playerGo.AddComponent<PlayerHealth>();
        var sensor = playerGo.AddComponent<SunExposureSensor>();
        sensor.SetSunLight(sun);
        var sb = playerGo.AddComponent<PlayerSunburnController>();

        // Nearby test enemy for Jade Fan Tier 2 Frost Shockwave
        var targetGo = Track(new GameObject("FrostShockVictim"));
        targetGo.tag = "Enemy";
        targetGo.transform.position = new Vector3(0f, 340f, 2.2f);
        targetGo.AddComponent<CharacterController>();
        var victim = targetGo.AddComponent<DesertEnemyController>();
        victim.Configure(EnemyArchetypeId.SunDuelist, null);

        yield return null;
        sensor.EvaluateImmediate();
        Assert.IsTrue(sb.IsExposedToSun, "Test player should be in direct sunlight.");

        // 1. Baseline heat gain over 2.0s without relics
        sb.ResetState();
        sb.Step(2.0f);
        float baseGain = sb.SunburnValue;

        // 2. Unlock & equip Cool Jade Fan (jade_sun_fan, Lv.6 -> T1 + T2 active, 44% Sun Resist)
        Assert.IsTrue(PlayerInventoryService.TryUnlockAccessory("jade_sun_fan"));
        PlayerInventoryService.SetAccessoryLevelForTests("jade_sun_fan", 6);
        Assert.IsTrue(PlayerInventoryService.TryEquipAccessory("jade_sun_fan", out _));
        var mods = PlayerInventoryService.GetCombatModifiers();
        Assert.AreEqual(44f, mods.SunResistancePct, 0.1f, "Jade Sun Fan Lv.6 should grant 20 + 6*4 = 44% Sun Resistance.");
        Assert.IsTrue(mods.JadeFanTier1ParryCool);
        Assert.IsTrue(mods.JadeFanTier2FrostShock);

        sb.ResetState();
        sb.Step(2.0f);
        float resistedGain = sb.SunburnValue;
        Assert.Less(resistedGain, baseGain * 0.62f, $"Jade Fan Sun Resistance should cut sun buildup (~0.56x), got {resistedGain:0.0} vs {baseGain:0.0}.");

        // Test Jade Fan T1 (-25 Sunburn, 2.2s pause) + T2 (3.5m Frost Shockwave in Scorched Edge -> 25 HP + 28 TT)
        float victimHpBefore = victim.HP;
        sb.SetSunburnForTests(72f, SunburnTier.ScorchedEdge);
        sb.NotifyPerfectParry();
        Assert.AreEqual(47f, sb.SunburnValue, 0.2f, "Jade Fan T1 Parry must shed 25 Sunburn (72 -> 47).");
        Assert.GreaterOrEqual(sb.HeatPauseTimeRemaining, 2.15f, "Jade Fan T1 must extend heat pause to 2.2s.");
        Assert.AreEqual(1, sb.FrostShockwaveTriggerCount, "Jade Fan T2 must trigger Frost Shockwave on Parry in Scorched Edge.");
        Assert.AreEqual(1, sb.LastFrostShockwaveHits, "Frost Shockwave must hit nearby enemy within 3.5m.");
        Assert.Less(victim.HP, victimHpBefore - 20f, "Frost Shockwave must deal 25 HP damage.");
        Assert.GreaterOrEqual(victim.Structure, 27f, "Frost Shockwave must deal 28 Structure damage.");

        // 3. Unlock & equip Solar Crown Ring (solar_crown_ring, Lv.7 -> T1 + T2 active!)
        Assert.IsTrue(PlayerInventoryService.TryUnlockAccessory("solar_crown_ring"));
        PlayerInventoryService.SetAccessoryLevelForTests("solar_crown_ring", 7);
        Assert.IsTrue(PlayerInventoryService.TryEquipAccessory("solar_crown_ring", out _));

        sb.SetSunburnForTests(75f, SunburnTier.ScorchedEdge);
        Assert.AreEqual(1.25f, sb.DamageMultiplier, 0.001f, "Solar Crown Ring T1 must boost Scorched Edge damage to 1.25x.");
        Assert.AreEqual(1.20f, sb.PostureBreakMultiplier, 0.001f, "Solar Crown Ring T1 must boost Scorched Edge posture break to 1.20x.");

        // Test Solar Crown Ring T2: Sunburned duration reduced to 2.5s; exiting grants 3.0s Cooled + 20 HP heal!
        health.TakeDamage(50f);
        float hpBeforeOverheat = health.HP;
        sb.SetSunburnForTests(99f, SunburnTier.ScorchedEdge);
        sb.AddDirectHeat(5f); // triggers Sunburned
        Assert.AreEqual(SunburnTier.Sunburned, sb.CurrentTier);
        Assert.LessOrEqual(sb.SunburnedTimeRemaining, 2.51f, "Solar Crown Ring T2 must cut Sunburned duration to 2.5s.");

        // Step 2.6s -> exits Sunburned, triggers Cooled 3.0s & heals +20 HP!
        sb.Step(2.6f);
        Assert.AreNotEqual(SunburnTier.Sunburned, sb.CurrentTier, "Sunburned must expire within 2.5s.");
        Assert.IsTrue(sb.IsCooled, "Solar Crown Ring T2 must grant Cooled on exiting Sunburned.");
        Assert.GreaterOrEqual(sb.CooledTimeRemaining, 2.9f, "Solar Crown Ring T2 must grant 3.0s Cooled.");
        Assert.Greater(health.HP, hpBeforeOverheat, "Solar Crown Ring T2 must heal +20 HP on exiting Sunburned.");
    }

    [UnityTest]
    public IEnumerator FullCampaignLoop_DojoAndStage1_HaveConnectedPortals_LiveEnemies_AndAll8RelicsWired()
    {
        // 1. Verify Dojo Hub (ZenithUnity)
        yield return SceneManager.LoadSceneAsync("ZenithUnity", LoadSceneMode.Single);
        yield return null;
        yield return null;

        var bossPortal = Object.FindAnyObjectByType<BossArenaPortalInteractable>();
        Assert.IsNotNull(bossPortal, "Dojo must preserve BossArenaPortalInteractable.");
        Assert.AreEqual("LavaBossArena", bossPortal.TargetSceneName);

        var dojoPortals = Object.FindObjectsByType<StageTransitionPortal>(FindObjectsSortMode.None);
        Assert.IsTrue(dojoPortals.Any(p => p.TargetSceneName == "Stage1_MountainForest"), "Dojo must have Expedition Portal to Stage1_MountainForest.");
        Assert.AreEqual(1, dojoPortals.Length, "Only the forest expedition should remain.");

        var upgUi = Object.FindAnyObjectByType<AccessoryUpgradeUI>(FindObjectsInactive.Include);
        Assert.IsNotNull(upgUi);
        Assert.AreEqual(8, upgUi.Accessories.Count);
        Assert.IsTrue(upgUi.Accessories.All(a => a.artwork != null || a.icon != null), "All 8 relics in Master SuFu Upgrade UI must have artwork sprites.");

        // 2. Verify Stage 1: Mountain Forest
        yield return SceneManager.LoadSceneAsync("Stage1_MountainForest", LoadSceneMode.Single);
        yield return null;
        yield return null;

        var s1Camps = Object.FindObjectsByType<EncounterZoneController>(FindObjectsSortMode.None);
        Assert.GreaterOrEqual(s1Camps.Length, 8, "Stage 1 must contain >= 8 live enemy camps.");
        var s1Enemies = Object.FindObjectsByType<DesertEnemyController>(FindObjectsSortMode.None);
        Assert.GreaterOrEqual(s1Enemies.Length, 20, "Stage 1 must contain >= 20 real rigged enemies.");
        foreach (var e in s1Enemies)
        {
            var anim = e.GetComponentInChildren<Animator>();
            Assert.IsNotNull(anim, $"Stage 1 enemy '{e.name}' missing Animator.");
            Assert.IsNotNull(anim.avatar, $"Stage 1 enemy '{e.name}' missing Avatar (causes T-pose!).");
            Assert.IsTrue(anim.avatar.isValid && anim.isHuman, $"Stage 1 enemy '{e.name}' must have valid Humanoid Avatar.");
        }

        var s1Portals = Object.FindObjectsByType<StageTransitionPortal>(FindObjectsSortMode.None);
        Assert.IsTrue(s1Portals.Any(p => p.TargetSceneName == "ZenithUnity"), "Stage 1 must have Return Portal to ZenithUnity.");
        Assert.AreEqual(1, s1Portals.Length);
        var summit = Object.FindAnyObjectByType<BossArenaPortalInteractable>();
        Assert.IsNotNull(summit);
        Assert.AreEqual("LavaBossArena", summit.TargetSceneName);
        Assert.IsTrue(Application.CanStreamedLevelBeLoaded(summit.TargetSceneName));
        var forestPlayer = Object.FindAnyObjectByType<PlayerController>();
        Assert.IsTrue(forestPlayer.Sunburn != null && forestPlayer.Sunburn.IsActive);
        Assert.IsNotNull(forestPlayer.GetComponent<SunExposureSensor>());
        Assert.AreEqual(1, Object.FindObjectsByType<PlayerSunburnController>(FindObjectsInactive.Include).Length);
        Assert.IsNotNull(Object.FindAnyObjectByType<SolarFlareController>());
    }

    [UnityTest]
    public IEnumerator Sunburned_SteppingUnderOverheadShade_ImmediatelyStopsHpBurnAndCoolsDown()
    {
        var sunGo = Track(new GameObject("ShadeTestSun"));
        sunGo.transform.rotation = Quaternion.Euler(52f, 32f, 0f); // exact angled Stage 1 sun
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;

        var playerGo = Track(new GameObject("ShadeTestPlayer"));
        playerGo.tag = "Player";
        playerGo.transform.position = new Vector3(0f, 350f, 0f);
        var health = playerGo.AddComponent<PlayerHealth>();
        var sensor = playerGo.AddComponent<SunExposureSensor>();
        sensor.SetSunLight(sun);
        var sb = playerGo.AddComponent<PlayerSunburnController>();

        yield return null;
        sensor.EvaluateImmediate();
        Assert.IsTrue(sb.IsExposedToSun, "Player in open desert must be exposed.");

        // Enter Sunburned (100%)
        sb.SetSunburnForTests(100f, SunburnTier.Sunburned);
        Assert.AreEqual(SunburnTier.Sunburned, sb.CurrentTier);

        // Place overhead pergola roof directly above player (even with angled 52 deg sun!)
        var roof = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
        roof.transform.position = new Vector3(0f, 353.6f, 0f);
        roof.transform.localScale = new Vector3(5.0f, 0.2f, 5.0f);
        Physics.SyncTransforms();

        sensor.EvaluateImmediate();
        Assert.IsFalse(sb.IsExposedToSun, "Standing directly under overhead pergola roof must count as shade.");

        float hpOnEnteringShade = health.HP;
        sb.Step(0.6f);
        Assert.AreEqual(hpOnEnteringShade, health.HP, 0.001f, "Stepping into shade must IMMEDIATELY stop Sunburn HP burn!");
        Assert.Less(sb.SunburnValue, 90f, "Stepping into shade must visibly cool Sunburn right away.");

        sb.Step(0.8f);
        Assert.AreNotEqual(SunburnTier.Sunburned, sb.CurrentTier, "Remaining in shade must rapidly clear Sunburned state.");
    }

    [UnityTest]
    public IEnumerator PlayerDeath_OutsideBossArena_CollapsesPlayerAndShowsDeathOverlayUI()
    {
        yield return SceneManager.LoadSceneAsync("Stage1_MountainForest", LoadSceneMode.Single);
        yield return null;
        yield return null;

        var player = Object.FindAnyObjectByType<PlayerController>();
        Assert.IsNotNull(player);
        var health = player.Health;
        Assert.IsNotNull(health);

        PlayerDeathOverlayUI.TryAttachForActiveScene();
        Assert.IsNotNull(PlayerDeathOverlayUI.Instance, "PlayerDeathOverlayUI must auto-attach in non-boss stages.");

        health.TakeDamage(999f);
        Assert.IsTrue(health.IsDead);

        yield return new WaitForSecondsRealtime(0.80f);

        Assert.IsTrue(player.HasCollapsedOnDeath, "Player must collapse cleanly on death instead of freezing upright in Hit_F.");
        Assert.IsTrue(PlayerDeathOverlayUI.Instance.IsTriggered, "Death overlay must trigger on PlayerHealth.OnDied.");
        Assert.IsTrue(PlayerDeathOverlayUI.Instance.IsModalVisible, "Death overlay modal must fade in cleanly with Retry / Dojo / Main Menu.");

        Time.timeScale = 1f;
    }

    [UnityTest]
    public IEnumerator EnemyHpBars_HaveValidSpritesAndShrinkImmediatelyOnHit_OverheadAndTopHud()
    {
        yield return SceneManager.LoadSceneAsync("Stage1_MountainForest", LoadSceneMode.Single);
        yield return null;
        yield return null;

        var enemy = Object.FindObjectsByType<DesertEnemyController>(FindObjectsSortMode.None)
            .FirstOrDefault(e => e != null && !e.IsDead);
        var hud = Object.FindAnyObjectByType<ZenithGameplayHUD>();
        Assert.IsNotNull(enemy, "Expected living DesertEnemyController in Stage 1.");
        Assert.IsNotNull(hud, "Expected ZenithGameplayHUD in Stage 1.");

        Assert.IsTrue(enemy.HasValidOverheadBarSprites,
            "Overhead HP & Structure bars MUST have non-null Sprites or Unity Image.Type.Filled renders stuck at 100%!");
        Assert.IsTrue(hud.HasValidEnemyBarSprites,
            "Top-center HUD enemy HP & Structure bars MUST have non-null Sprites!");

        Assert.AreEqual(1.0f, enemy.DisplayedHpFill, 0.01f, "Full HP enemy should start at 1.0 fill.");

        // Hit enemy for 55 HP & 30 Structure
        enemy.TakeCombatHit(Vector3.forward, 6f, hpDamage: 55f, structureDamage: 30f, isHeavy: false, isAvoidCounter: false);
        yield return null;
        yield return null;

        float expectedHpNorm = enemy.HPNormalized;
        Assert.Less(expectedHpNorm, 0.85f, "Enemy HP must drop on TakeCombatHit.");
        Assert.AreEqual(expectedHpNorm, enemy.DisplayedHpFill, 0.02f,
            $"Overhead HP bar fill ({enemy.DisplayedHpFill:0.00}) did not shrink to match enemy HP ({expectedHpNorm:0.00})!");
        Assert.AreEqual(enemy.StructureNormalized, enemy.DisplayedStructureFill, 0.02f,
            "Overhead Structure bar fill did not update on hit!");
        Assert.AreEqual(expectedHpNorm, hud.DisplayedEnemyHpFill, 0.02f,
            $"Top-center HUD Enemy HP bar ({hud.DisplayedEnemyHpFill:0.00}) did not shrink to match hit enemy ({expectedHpNorm:0.00})!");
    }

    [UnityTest]
    public IEnumerator EnemyAnimatorAndMovement_Uses8WayCombatLocomotionAndMatchesGroundVelocity()
    {
        yield return SceneManager.LoadSceneAsync("Stage1_MountainForest", LoadSceneMode.Single);
        yield return null;
        yield return null;

        var player = Object.FindAnyObjectByType<PlayerController>();
        Assert.IsNotNull(player);
        var cc = player.GetComponent<CharacterController>();
        var enemy = Object.FindObjectsByType<DesertEnemyController>(FindObjectsInactive.Exclude)
            .Where(e => !e.IsDead && e.Archetype == EnemyArchetypeId.ForestSwordsman)
            .OrderBy(e => (e.transform.position - player.transform.position).sqrMagnitude)
            .FirstOrDefault();
        Assert.IsNotNull(enemy, "Expected a live swordsman on the forest approach.");

        var anim = enemy.GetComponentInChildren<Animator>();
        Assert.IsNotNull(anim);
        Assert.IsTrue(anim.HasState(0, Animator.StringToHash("CombatLocomotion")),
            "EnemyAnimator.controller must contain 8-way 2D CombatLocomotion state to prevent sliding!");
        Assert.IsTrue(anim.parameters.Any(p => p.name == "MoveX") && anim.parameters.Any(p => p.name == "MoveZ"),
            "EnemyAnimator.controller must define MoveX and MoveZ float parameters.");

        // Place player 7.5m away from the duelist so the enemy aggros and moves cleanly
        Vector3 targetPos = enemy.transform.position + enemy.transform.forward * 7.5f;
        cc.enabled = false;
        player.transform.position = targetPos + Vector3.up * 0.97f;
        cc.enabled = true;
        Physics.SyncTransforms();

        enemy.AlertFromZone(player);
        Vector3 startPos = enemy.transform.position;
        float maxBlendMag = 0f;
        float elapsed = 0f;
        while (elapsed < 0.75f)
        {
            yield return null;
            elapsed += Time.deltaTime;
            float mag = Mathf.Sqrt(enemy.CurrentAnimMoveX * enemy.CurrentAnimMoveX + enemy.CurrentAnimMoveZ * enemy.CurrentAnimMoveZ);
            if (mag > maxBlendMag) maxBlendMag = mag;
        }

        float movedDist = Vector3.Distance(
            new Vector3(startPos.x, 0f, startPos.z),
            new Vector3(enemy.transform.position.x, 0f, enemy.transform.position.z));
        Assert.Greater(movedDist, 0.20f, "Aggroed enemy should move cleanly toward/around player.");
        Assert.Greater(maxBlendMag, 0.12f, "Moving enemy must drive 2D MoveX/MoveZ locomotion blend values (no idle sliding!).");
    }
}
