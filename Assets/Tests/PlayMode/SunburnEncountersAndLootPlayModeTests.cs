using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>
/// Full PlayMode verification for spec/SPEC-sunburn-encounters-and-loot.md AND
/// connected multi-stage campaign progression (Dojo <-> Stage 1 -> Stage 2 -> LavaBossArena).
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
        Assert.AreEqual(8, PlayerInventoryService.Accessories.Count, "Inventory should contain 6 classic + 2 new Stage 2 Sunburn relics.");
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
    public IEnumerator Stage2SunburnRidge_LiveScene_Has10Camps26Enemies_8CuratedChests_AndConnectedPortals()
    {
        yield return SceneManager.LoadSceneAsync("Stage2_SunburnRidge", LoadSceneMode.Single);
        yield return null;
        yield return null;

        var camps = Object.FindObjectsByType<EncounterZoneController>(FindObjectsSortMode.None);
        Assert.AreEqual(10, camps.Length, "Stage 2 must contain 10 live EncounterZoneController camps.");

        var enemies = Object.FindObjectsByType<DesertEnemyController>(FindObjectsSortMode.None);
        Assert.AreEqual(26, enemies.Length, "Stage 2 must spawn 26 real rigged enemies across Zones 2-6.");
        foreach (var e in enemies)
        {
            Assert.AreEqual("Enemy", e.gameObject.tag, $"Enemy '{e.name}' must be tagged 'Enemy'.");
            Assert.IsNull(e.GetComponent<PlayerSunburnController>(), $"Enemy '{e.name}' must NOT carry Sunburn.");
            var anim = e.GetComponentInChildren<Animator>();
            Assert.IsNotNull(anim, $"Enemy '{e.name}' must have humanoid Animator.");
            Assert.IsNotNull(anim.runtimeAnimatorController, $"Enemy '{e.name}' must use EnemyAnimator.controller.");
            Assert.IsNotNull(anim.avatar, $"Enemy '{e.name}' missing Avatar (causes T-pose!).");
            Assert.IsTrue(anim.avatar.isValid && anim.isHuman, $"Enemy '{e.name}' must have a valid Humanoid Avatar (prevents T-pose!).");
        }

        // Verify 8 curated chests unlocking all 4 classic + 2 new Sunburn relics!
        var chests = Object.FindObjectsByType<LootChest>(FindObjectsSortMode.None);
        Assert.AreEqual(8, chests.Length, "Stage 2 must have 8 curated chests.");
        var unlockedRelicIds = chests.Select(c => c.Loot.unlockAccessoryId).Where(id => !string.IsNullOrEmpty(id)).ToHashSet();
        Assert.IsTrue(unlockedRelicIds.Contains("tiger_beads"), "Missing tiger_beads chest in Stage 2.");
        Assert.IsTrue(unlockedRelicIds.Contains("void_sigil"), "Missing void_sigil chest in Stage 2.");
        Assert.IsTrue(unlockedRelicIds.Contains("jade_sun_fan"), "Missing NEW jade_sun_fan vault chest in Stage 2.");
        Assert.IsTrue(unlockedRelicIds.Contains("thunder_ring"), "Missing thunder_ring chest in Stage 2.");
        Assert.IsTrue(unlockedRelicIds.Contains("iron_gourd"), "Missing iron_gourd chest in Stage 2.");
        Assert.IsTrue(unlockedRelicIds.Contains("solar_crown_ring"), "Missing NEW solar_crown_ring summit chest in Stage 2.");

        // Verify physical world supply caches
        var supplies = Object.FindObjectsByType<WorldLootPickup>(FindObjectsSortMode.None);
        Assert.GreaterOrEqual(supplies.Length, 6, "Stage 2 must contain >= 6 physical world supply pickups.");

        // Verify connected Return Portal & Summit Boss Portal
        var portals = Object.FindObjectsByType<StageTransitionPortal>(FindObjectsSortMode.None);
        Assert.AreEqual(2, portals.Length, "Stage 2 must contain Return Dojo portal and Summit Boss portal.");
        var returnPortal = portals.FirstOrDefault(p => p.TargetSceneName == "ZenithUnity");
        var bossPortal = portals.FirstOrDefault(p => p.TargetSceneName == "LavaBossArena");
        Assert.IsNotNull(returnPortal, "Stage 2 missing Return Portal to ZenithUnity.");
        Assert.IsFalse(returnPortal.IsLocked, "Return Portal to Dojo must be unlocked.");
        Assert.IsNotNull(bossPortal, "Stage 2 missing Summit Portal to LavaBossArena.");
        Assert.IsTrue(bossPortal.IsLocked, "Summit Portal to LavaBossArena must start sealed until Zone 6 Solar Alignment Ritual completes.");
        var altar = Object.FindAnyObjectByType<SolarAlignmentAltar>();
        Assert.IsNotNull(altar, "Zone 6 must contain SolarAlignmentAltar for the 3-Mirror Sundial Ritual.");
        Assert.AreEqual(3, altar.RequiredCount, "Zone 6 SolarAlignmentAltar must require 3 BronzeSunMirrors.");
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
        Assert.IsTrue(dojoPortals.Any(p => p.TargetSceneName == "Stage2_SunburnRidge"), "Dojo must have Expedition Portal to Stage2_SunburnRidge.");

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
        var toStage2 = s1Portals.FirstOrDefault(p => p.TargetSceneName == "Stage2_SunburnRidge");
        Assert.IsNotNull(toStage2, "Stage 1 must have Summit Expedition Portal to Stage2_SunburnRidge.");
        Assert.IsTrue(toStage2.IsLocked, "Stage 1 Summit Portal to Stage 2 must be guarded by Summit Guardians.");
    }

    [UnityTest]
    public IEnumerator Sunburned_SteppingUnderOverheadShade_ImmediatelyStopsHpBurnAndCoolsDown()
    {
        var sunGo = Track(new GameObject("ShadeTestSun"));
        sunGo.transform.rotation = Quaternion.Euler(52f, 32f, 0f); // exact angled Stage 2 sun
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
        yield return SceneManager.LoadSceneAsync("Stage2_SunburnRidge", LoadSceneMode.Single);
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
    public IEnumerator Stage2Live_EveryZoneShadeSpot_ImmediatelyStopsBurnAndCoolsWithZeroHpLoss()
    {
        yield return SceneManager.LoadSceneAsync("Stage2_SunburnRidge", LoadSceneMode.Single);
        yield return null;
        yield return null;

        var player = Object.FindAnyObjectByType<PlayerController>();
        var cc = player.GetComponent<CharacterController>();
        var sb = player.Sunburn;
        var sensor = sb.Sensor;
        var health = player.Health;
        var terrain = Object.FindAnyObjectByType<Terrain>();
        Light sun = RenderSettings.sun;

        Assert.IsNotNull(player);
        Assert.IsNotNull(sb);
        Assert.IsNotNull(sensor);
        Assert.IsNotNull(terrain);
        Assert.IsNotNull(sun);

        float GroundY(float x, float z) => terrain.SampleHeight(new Vector3(x, 0f, z)) + terrain.transform.position.y;
        void MovePlayerTo(float x, float z, float extraY = 0f)
        {
            cc.enabled = false;
            player.transform.position = new Vector3(x, GroundY(x, z) + 0.97f + extraY, z);
            cc.enabled = true;
            Physics.SyncTransforms();
        }

        // Compute visual ground shadow shift for a 3.6m tall shade roof from the real Stage 2 Directional Light
        Vector3 sunFwd = sun.transform.forward.normalized;
        Vector2 shift36 = new Vector2(sunFwd.x, sunFwd.z) * (3.6f / Mathf.Max(0.1f, -sunFwd.y));

        // 1. Open sunlit spawn must register as sunlit
        MovePlayerTo(0f, -162f);
        sensor.EvaluateImmediate();
        Assert.IsTrue(sb.IsExposedToSun, "Open Zone 1 desert road must register as sunlit.");

        // 2. Test real shade spots across Zones 1-6 (including far edges of ground shadows!)
        (string name, Vector2 xz, float extraY)[] shadeSpots =
        {
            ("Z1_WestPergola_Interior",       new Vector2(-12.5f, -162.5f), 0f),
            ("Z1_WestPergola_ShadowCenter",   new Vector2(-12.5f, -162.5f) + shift36, 0f),
            ("Z1_WestPergola_ShadowFarEdge",  new Vector2(-12.5f, -162.5f) + shift36 * 1.45f, 0f),
            ("Z1_NorthPergola_Interior",      new Vector2(0f, -140f), 0f),
            ("Z1_SunGate_GroundShadow",       new Vector2(0f, -155f) + shift36 * 1.4f, 0f),
            ("Z2_WaystationPavilion_Shade",   new Vector2(-125f, -85f), 0.30f),
            ("Z2_SouthPergola_Shadow",        new Vector2(-107.5f, -90f) + shift36, 0f),
            ("Z3_Arch0_GroundShadow",         new Vector2(-125f, 15f) + shift36 * 1.15f, 0f),
            ("Z4_OutpostPavilion_Shade",      new Vector2(-17.5f, 47.5f), 0.30f),
            ("Z4_SouthPergola_Shadow",        new Vector2(12.5f, 35f) + shift36, 0f),
        };

        foreach (var spot in shadeSpots)
        {
            MovePlayerTo(spot.xz.x, spot.xz.y, spot.extraY);
            sb.SetSunburnForTests(100f, SunburnTier.Sunburned);
            sensor.EvaluateImmediate();
            Assert.IsFalse(sb.IsExposedToSun, $"Player stood in visual shade '{spot.name}' at ({spot.xz.x:0.1},{spot.xz.y:0.1}) but sensor reported SUN!");

            float hpBefore = health.HP;
            sb.Step(0.50f);
            Assert.AreEqual(hpBefore, health.HP, 0.001f, $"Player lost HP in shade '{spot.name}'!");
            Assert.Less(sb.SunburnValue, 88f, $"Sunburn failed to cool down in shade '{spot.name}'.");
        }

        // 3. Also test Zone 6 rotating Sundial Gnomon blade shadow!
        var sundial = Object.FindObjectsByType<SundialGnomonRotator>(FindObjectsSortMode.None)
            .FirstOrDefault(s => s.name.Contains("Z6_ZenithSundialObelisk"));
        Assert.IsNotNull(sundial, "Zone 6 Sundial Gnomon rotator missing.");
        sundial.SetYawImmediate(0f); // blade extends along +Z from (0, 170) to (0, 192)
        MovePlayerTo(0f, 178f, extraY: 1.55f);
        sb.SetSunburnForTests(100f, SunburnTier.Sunburned);
        sensor.EvaluateImmediate();
        Assert.IsFalse(sb.IsExposedToSun, "Standing under Zone 6 Sundial Gnomon blade must register as shade.");
        float z6HpBefore = health.HP;
        sb.Step(0.50f);
        Assert.AreEqual(z6HpBefore, health.HP, 0.001f, "Player lost HP under Zone 6 Sundial Gnomon shadow!");
    }

    [UnityTest]
    public IEnumerator Stage2Live_Zone6ThienDinh_WalkableWithoutInvisibleWalls_AndJumpNeverStepsOnAir()
    {
        yield return SceneManager.LoadSceneAsync("Stage2_SunburnRidge", LoadSceneMode.Single);
        yield return null;
        yield return null;

        var player = Object.FindAnyObjectByType<PlayerController>();
        var cc = player.GetComponent<CharacterController>();
        var terrain = Object.FindAnyObjectByType<Terrain>();
        Assert.IsNotNull(player);
        Assert.IsNotNull(cc);
        Assert.IsNotNull(terrain);

        // Disable Zone 6 enemies during pure locomotion/jump physics test so combat knockback doesn't interfere
        foreach (var e in Object.FindObjectsByType<DesertEnemyController>(FindObjectsSortMode.None))
        {
            e.gameObject.SetActive(false);
        }

        float GroundY(float x, float z) => terrain.SampleHeight(new Vector3(x, 0f, z)) + terrain.transform.position.y;
        float z6CenterGroundY = GroundY(0f, 170f);

        // 1. Place player outside Zone 6 South approach ramp toe (z = 125) and walk straight North onto Thien Dinh Dai (z -> 165)
        cc.enabled = false;
        player.transform.position = new Vector3(0f, GroundY(0f, 125f) + 1.05f, 125f);
        cc.enabled = true;
        Physics.SyncTransforms();

        // Settle onto ground
        for (int i = 0; i < 10; i++)
        {
            cc.Move(new Vector3(0f, -15f * 0.02f, 0f));
        }

        float maxWalkY = float.MinValue;
        for (int step = 0; step < 280; step++)
        {
            // Walk straight North at 6 m/s (with gentle gravity) across buried ramp toe and outer/inner sundial discs
            cc.Move(new Vector3(0f, -6.0f * 0.03f, 6.0f * 0.03f));
            if (player.transform.position.y > maxWalkY) maxWalkY = player.transform.position.y;
            if (player.transform.position.z >= 165.0f) break;
        }

        Assert.GreaterOrEqual(player.transform.position.z, 165.0f,
            $"Player was blocked trying to walk onto Zone 6 Thien Dinh Dai! Stopped at z={player.transform.position.z:0.2}, y={player.transform.position.y:0.2}.");
        Assert.LessOrEqual(maxWalkY, z6CenterGroundY + 3.5f,
            $"Player walked up onto an invisible air dome in Zone 6! maxY={maxWalkY:0.2} vs dais ground={z6CenterGroundY:0.2}.");

        // 2. Test REAL Jump right on Zone 6 Dais (where player just walked!) — must rise cleanly, zero stepOffset in air, and land back at exact dais Y!
        float settleTime = 0f;
        while (!player.IsGrounded && settleTime < 1.5f)
        {
            settleTime += Time.deltaTime;
            yield return null;
        }
        yield return null;

        float startY = player.transform.position.y;
        Assert.IsTrue(player.IsGrounded, $"Player must be grounded on Zone 6 dais before jumping (pos={player.transform.position}).");

        player.TriggerJump();
        float peakY = startY;
        bool sawZeroStepOffsetInAir = false;
        bool leftGround = false;
        float airElapsed = 0f;

        while (airElapsed < 2.5f)
        {
            yield return null;
            airElapsed += Time.deltaTime;
            float y = player.transform.position.y;
            if (y > peakY) peakY = y;
            if (!player.IsGrounded)
            {
                leftGround = true;
                if (cc.stepOffset <= 0.001f) sawZeroStepOffsetInAir = true;
            }
            if (leftGround && player.IsGrounded && airElapsed > 0.25f) break;
        }

        float endY = player.transform.position.y;
        Assert.IsTrue(leftGround, "Jump must lift player off the Zone 6 dais.");
        Assert.IsTrue(sawZeroStepOffsetInAir, "CharacterController.stepOffset must be 0 while airborne to prevent stepping on air!");
        Assert.GreaterOrEqual(peakY, startY + 1.0f, $"Jump apex too low ({peakY - startY:0.2}m) — invisible ceiling or air-step blocked jump!");
        Assert.Less(Mathf.Abs(endY - startY), 0.25f, $"Player landed at wrong height ({endY:0.2} vs {startY:0.2}) — stepped on invisible air!");
    }

    [UnityTest]
    public IEnumerator EnemyHpBars_HaveValidSpritesAndShrinkImmediatelyOnHit_OverheadAndTopHud()
    {
        yield return SceneManager.LoadSceneAsync("Stage2_SunburnRidge", LoadSceneMode.Single);
        yield return null;
        yield return null;

        var enemy = Object.FindObjectsByType<DesertEnemyController>(FindObjectsSortMode.None)
            .FirstOrDefault(e => e != null && !e.IsDead);
        var hud = Object.FindAnyObjectByType<ZenithGameplayHUD>();
        Assert.IsNotNull(enemy, "Expected living DesertEnemyController in Stage 2.");
        Assert.IsNotNull(hud, "Expected ZenithGameplayHUD in Stage 2.");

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
        yield return SceneManager.LoadSceneAsync("Stage2_SunburnRidge", LoadSceneMode.Single);
        yield return null;
        yield return null;

        var player = Object.FindAnyObjectByType<PlayerController>();
        var cc = player.GetComponent<CharacterController>();
        var enemy = Object.FindObjectsByType<DesertEnemyController>(FindObjectsSortMode.None)
            .FirstOrDefault(e => e != null && !e.IsDead && e.Archetype == EnemyArchetypeId.SunDuelist);
        Assert.IsNotNull(player);
        Assert.IsNotNull(enemy);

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

    [UnityTest]
    public IEnumerator Stage2Live_Zone6SolarAlignmentRitual_Aligning3MirrorsEscalatesSundialAndUnlocksBossPortalWithoutKillingEnemies()
    {
        yield return SceneManager.LoadSceneAsync("Stage2_SunburnRidge", LoadSceneMode.Single);
        yield return null;
        yield return null;
        Physics.SyncTransforms();

        var altar = Object.FindAnyObjectByType<SolarAlignmentAltar>();
        Assert.IsNotNull(altar, "Z6_SolarAlignmentAltar missing in Stage2_SunburnRidge.");
        Assert.AreEqual(3, altar.RequiredCount);
        Assert.AreEqual(0, altar.AlignedCount);
        Assert.IsFalse(altar.IsCompleted);

        var bossPortal = altar.TargetPortal;
        Assert.IsNotNull(bossPortal, "SolarAlignmentAltar must link to Portal_S2_ToLavaBossArena.");
        Assert.AreEqual("LavaBossArena", bossPortal.TargetSceneName);
        Assert.IsTrue(bossPortal.IsLocked, "Summit Boss Portal must start sealed before ritual.");
        Assert.IsNotNull(altar.PortalConduitBeam);
        Assert.IsFalse(altar.PortalConduitBeam.enabled, "Conduit beam must stay off before 3/3 mirrors converge.");

        var sundial = altar.SundialRotator;
        Assert.IsNotNull(sundial, "SolarAlignmentAltar must link to Z6_ZenithSundialObelisk.");
        Assert.AreEqual(18f, sundial.DegreesPerSecond, 0.1f, "Sundial Gnomon starts at 18 deg/s.");

        var flare = Object.FindAnyObjectByType<SolarFlareController>();
        Assert.IsNotNull(flare);

        var z6Camp = Object.FindObjectsByType<EncounterZoneController>(FindObjectsSortMode.None)
            .FirstOrDefault(z => z.name.Contains("Z6_Vanguard"));
        Assert.IsNotNull(z6Camp, "Z6_Vanguard_Sundial camp missing.");
        Assert.AreEqual(3, z6Camp.AliveEnemyCount, "All 3 Zone 6 Vanguard elites must start alive.");

        // Ensure Gnomon blade points North (0 deg), cleanly away from West / East / South-East mirrors during deterministic alignment test
        sundial.SetYawImmediate(0f);
        Physics.SyncTransforms();

        var mirrors = altar.RequiredMirrors;
        Assert.AreEqual(3, mirrors.Length);

        // Mirror 1 (West: 0 -> 45 -> 90 deg)
        mirrors[0].RotateStep();
        mirrors[0].RotateStep();
        mirrors[0].SetYawImmediate(mirrors[0].TargetYawDeg);
        Physics.SyncTransforms();
        for (int s = 0; s < 10; s++) mirrors[0].UpdateBeam(0.06f);

        Assert.IsTrue(mirrors[0].IsLockedInRitual, "West BronzeSunMirror must lock into altar after 2 rotations.");
        Assert.AreEqual(1, altar.AlignedCount);
        Assert.GreaterOrEqual(sundial.DegreesPerSecond, 23.9f, "Aligning mirror 1/3 must escalate Sundial Gnomon speed to 24 deg/s.");
        Assert.IsTrue(bossPortal.IsLocked, "Boss Portal must stay sealed at 1/3 mirrors.");

        // Mirror 2 (East: 180 -> 225 -> 270 deg)
        mirrors[1].RotateStep();
        mirrors[1].RotateStep();
        mirrors[1].SetYawImmediate(mirrors[1].TargetYawDeg);
        Physics.SyncTransforms();
        for (int s = 0; s < 10; s++) mirrors[1].UpdateBeam(0.06f);

        Assert.IsTrue(mirrors[1].IsLockedInRitual, "East BronzeSunMirror must lock into altar after 2 rotations.");
        Assert.AreEqual(2, altar.AlignedCount);
        Assert.GreaterOrEqual(sundial.DegreesPerSecond, 29.9f, "Aligning mirror 2/3 must escalate Sundial Gnomon speed to 30 deg/s.");
        Assert.AreNotEqual(SolarFlarePhase.Calm, flare.CurrentPhase, "Aligning mirror 2/3 must escalate Solar Flare out of Calm.");
        Assert.IsTrue(bossPortal.IsLocked, "Boss Portal must stay sealed at 2/3 mirrors.");

        // Mirror 3 (South-East: 225 -> 270 -> 315 deg)
        mirrors[2].RotateStep();
        mirrors[2].RotateStep();
        mirrors[2].SetYawImmediate(mirrors[2].TargetYawDeg);
        Physics.SyncTransforms();
        for (int s = 0; s < 10; s++) mirrors[2].UpdateBeam(0.06f);

        Assert.IsTrue(mirrors[2].IsLockedInRitual, "South-East BronzeSunMirror must lock into altar after 2 rotations.");
        Assert.AreEqual(3, altar.AlignedCount);
        Assert.IsTrue(altar.IsCompleted, "SolarAlignmentAltar must complete at 3/3 mirrors.");
        Assert.IsTrue(altar.PortalConduitBeam.enabled, "Golden Solar Conduit Beam must ignite toward Portal_S2_ToLavaBossArena.");
        Assert.IsFalse(bossPortal.IsLocked, "Completing the 3-Mirror Solar Alignment Ritual must immediately unlock Portal_S2_ToLavaBossArena!");
        Assert.AreEqual(3, z6Camp.AliveEnemyCount, "Zone 6 Vanguard enemies must NOT need to be killed to unlock the next stage!");
    }
}
