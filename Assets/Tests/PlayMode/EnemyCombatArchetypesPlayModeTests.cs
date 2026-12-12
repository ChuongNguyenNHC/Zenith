using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public sealed class EnemyCombatArchetypesPlayModeTests
{
    private GameObject testRoot;

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        if (testRoot != null)
        {
            Object.Destroy(testRoot);
            testRoot = null;
        }
        foreach (var proj in Object.FindObjectsByType<EnemySkillProjectile>(FindObjectsInactive.Include))
        {
            if (proj != null) Object.Destroy(proj.gameObject);
        }
        foreach (var vfx in Object.FindObjectsByType<EnemyShockwaveRingVFX>(FindObjectsInactive.Include))
        {
            if (vfx != null) Object.Destroy(vfx.gameObject);
        }
        Time.timeScale = 1f;
        yield return null;
    }

    private (PlayerController player, PlayerHealth health, DesertEnemyController enemy) SetupArenaWithEnemy(
        EnemyArchetypeId arch, float separationMeters = 2.0f)
    {
        Time.timeScale = 1f;
        PlayerInventoryService.ResetToDefaults(notify: false);
        PlayerSkillService.ResetToDefaults(notify: false);

        testRoot = new GameObject("EnemyArchetypesTestRoot");

        var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
        floor.name = "ArenaFloor";
        floor.transform.SetParent(testRoot.transform, false);
        floor.transform.localScale = new Vector3(6f, 1f, 6f);

        var playerGo = new GameObject("TestPlayer");
        playerGo.tag = "Player";
        playerGo.transform.SetParent(testRoot.transform, false);
        playerGo.transform.position = new Vector3(0f, 0.2f, 0f);
        var pcc = playerGo.AddComponent<CharacterController>();
        pcc.height = 1.8f;
        pcc.radius = 0.35f;
        pcc.center = new Vector3(0f, 0.9f, 0f);
        var health = playerGo.AddComponent<PlayerHealth>();
        var player = playerGo.AddComponent<PlayerController>();

        var enemyGo = new GameObject($"TestEnemy_{arch}");
        enemyGo.tag = "Enemy";
        enemyGo.transform.SetParent(testRoot.transform, false);
        enemyGo.transform.position = new Vector3(0f, 0.2f, separationMeters);
        enemyGo.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        var ecc = enemyGo.AddComponent<CharacterController>();
        ecc.height = 1.85f;
        ecc.radius = 0.42f;
        ecc.center = new Vector3(0f, 0.92f, 0f);
        var rig = enemyGo.AddComponent<EnemyWeaponRig>();
        rig.Configure(EnemyMovesetCatalog.GetWeaponKind(arch));
        var enemy = enemyGo.AddComponent<DesertEnemyController>();
        enemy.Configure(arch, null, 2.5f, 30f);

        return (player, health, enemy);
    }

    [UnityTest]
    public IEnumerator AllStage1AndStage2Enemies_MountDistinct3DWeapons_WithZeroWeaponColliders()
    {
        // Stage 1: ForestScout (TwinDaggers=2), ForestSwordsman (SteelSword=1), ForestBrute (HeavyGreatAxe=1)
        yield return SceneManager.LoadSceneAsync("Stage1_MountainForest");
        yield return null;
        yield return null;

        var s1Enemies = Object.FindObjectsByType<DesertEnemyController>(FindObjectsInactive.Exclude);
        Assert.GreaterOrEqual(s1Enemies.Length, 20, "Stage 1 must have its live Forest Bandit camps.");

        int scouts = 0, swordsmen = 0, brutes = 0;
        foreach (var e in s1Enemies)
        {
            Assert.IsNull(e.GetComponent<PlayerSunburnController>(), $"Enemy '{e.name}' must never have PlayerSunburnController.");
            Assert.IsNull(e.GetComponent<SunExposureSensor>(), $"Enemy '{e.name}' must never have SunExposureSensor.");

            var rig = e.WeaponRig ?? e.GetComponent<EnemyWeaponRig>();
            Assert.IsNotNull(rig, $"Stage 1 enemy '{e.name}' missing EnemyWeaponRig.");
            rig.EnsureWeaponsMounted();

            EnemyWeaponKind expectedKind = EnemyMovesetCatalog.GetWeaponKind(e.Archetype);
            Assert.AreEqual(expectedKind, rig.WeaponKind, $"Wrong weapon kind on '{e.name}'.");
            int expectedCount = expectedKind == EnemyWeaponKind.TwinDaggers ? 2 : 1;
            Assert.AreEqual(expectedCount, rig.MountedWeaponCount, $"Expected {expectedCount} mounted 3D weapon(s) on '{e.name}'.");

            foreach (var w in rig.MountedWeapons)
            {
                Assert.IsNotNull(w);
                Assert.AreEqual(0, w.GetComponentsInChildren<Collider>(true).Length,
                    $"Weapon '{w.name}' on '{e.name}' must have zero colliders.");
            }

            if (e.Archetype == EnemyArchetypeId.ForestScout) scouts++;
            else if (e.Archetype == EnemyArchetypeId.ForestSwordsman) swordsmen++;
            else if (e.Archetype == EnemyArchetypeId.ForestBrute) brutes++;
        }

        Assert.Greater(scouts, 0, "Stage 1 must contain ForestScout.");
        Assert.Greater(swordsmen, 0, "Stage 1 must contain ForestSwordsman.");
        Assert.Greater(brutes, 0, "Stage 1 must contain ForestBrute.");

        // Verify shared EnemyAnimator has all 14 required combat states + GuardStance
        var sampleAnim = s1Enemies[0].GetComponentInChildren<Animator>(true);
        Assert.IsNotNull(sampleAnim, "Stage 1 enemy missing Animator.");
        Assert.IsNotNull(sampleAnim.runtimeAnimatorController, "Enemy Animator missing controller.");
        foreach (string stateName in EnemyMovesetCatalog.AllRequiredAnimStates)
        {
            Assert.IsTrue(sampleAnim.HasState(0, Animator.StringToHash(stateName)),
                $"EnemyAnimator missing required moveset state '{stateName}'.");
        }
        Assert.IsTrue(sampleAnim.HasState(0, Animator.StringToHash("GuardStance")),
            "EnemyAnimator missing GuardStance state.");

        // Stage 2: DuneAssassin (TwinDaggers=2), SunDuelist (SteelSword=1), SolarEnforcer (HeavyWarHammer=1)
        yield return SceneManager.LoadSceneAsync("Stage2_SunburnRidge");
        yield return null;
        yield return null;

        var s2Enemies = Object.FindObjectsByType<DesertEnemyController>(FindObjectsInactive.Exclude);
        Assert.GreaterOrEqual(s2Enemies.Length, 20, "Stage 2 must have its live Desert camps.");

        foreach (var e in s2Enemies)
        {
            Assert.IsNull(e.GetComponent<PlayerSunburnController>(), $"Stage 2 enemy '{e.name}' must never have Sunburn.");
            var rig = e.WeaponRig ?? e.GetComponent<EnemyWeaponRig>();
            Assert.IsNotNull(rig, $"Stage 2 enemy '{e.name}' missing EnemyWeaponRig.");
            rig.EnsureWeaponsMounted();
            EnemyWeaponKind expectedKind = EnemyMovesetCatalog.GetWeaponKind(e.Archetype);
            Assert.AreEqual(expectedKind, rig.WeaponKind);
            int expectedCount = expectedKind == EnemyWeaponKind.TwinDaggers ? 2 : 1;
            Assert.AreEqual(expectedCount, rig.MountedWeaponCount, $"Expected {expectedCount} weapon(s) on Stage 2 '{e.name}'.");
        }
    }

    [UnityTest]
    public IEnumerator Scout_BackstepAndShadowFanKunai_TriggersOnConsecutiveLightHits()
    {
        var (player, _, scout) = SetupArenaWithEnemy(EnemyArchetypeId.ForestScout, 2.0f);
        yield return null;
        scout.AlertFromZone(player);

        // Two consecutive light strikes -> triggers Shadow Backstep!
        scout.TakeCombatHit(Vector3.forward, 2f, 8f, 5f, isHeavy: false, isAvoidCounter: false);
        yield return new WaitForSeconds(0.08f);
        scout.TakeCombatHit(Vector3.forward, 2f, 8f, 5f, isHeavy: false, isAvoidCounter: false);
        yield return null;

        Assert.GreaterOrEqual(scout.BackstepCount, 1, "ForestScout must trigger Shadow Backstep after 2 consecutive light hits.");
        Assert.AreEqual(DesertEnemyController.AIState.Backstep, scout.CurrentState);

        // Trigger signature skill ShadowFanKunai and wait for throw frame
        scout.transform.position = new Vector3(0f, 0.2f, 5.5f);
        Physics.SyncTransforms();
        scout.ForceTriggerSkillNow(player);

        float wait = 1.6f;
        int kunaiCount = 0;
        while (wait > 0f && kunaiCount < 3)
        {
            wait -= Time.deltaTime;
            var projs = Object.FindObjectsByType<EnemySkillProjectile>(FindObjectsInactive.Exclude);
            kunaiCount = projs.Count(p => p.SkillKind == EnemySkillKind.ShadowFanKunai);
            yield return null;
        }

        Assert.AreEqual(EnemySkillKind.ShadowFanKunai, scout.LastCastSkill);
        Assert.GreaterOrEqual(scout.SkillCastCount, 1);
        Assert.GreaterOrEqual(kunaiCount, 3, "ShadowFanKunai must launch a 3-kunai spread.");
    }

    [UnityTest]
    public IEnumerator Scout_AnkleTripMixup_TransitionsFromHighToLowSweep()
    {
        var (player, _, scout) = SetupArenaWithEnemy(EnemyArchetypeId.DuneAssassin, 1.9f);
        yield return null;

        scout.AlertFromZone(player);
        scout.ForceNextPattern("scout_ankle_trip");

        bool sawHighStep0 = false;
        bool sawLowStep1 = false;
        float t = 2.6f;
        while (t > 0f && !(sawHighStep0 && sawLowStep1))
        {
            t -= Time.deltaTime;
            if (scout.CurrentPatternId == "scout_ankle_trip")
            {
                if (scout.CurrentStepIndex == 0 && scout.PendingAttackHeight == AttackHeight.HighMid)
                    sawHighStep0 = true;
                if (scout.CurrentStepIndex == 1 && scout.PendingAttackHeight == AttackHeight.Low && scout.IsLowSweep)
                    sawLowStep1 = true;
            }
            yield return null;
        }

        Assert.IsTrue(sawHighStep0, "Ankle Trip step 0 must open with High/Mid knee strike.");
        Assert.IsTrue(sawLowStep1, "Ankle Trip step 1 must follow up with Low sweep.");
    }

    [UnityTest]
    public IEnumerator Duelist_ActiveGuard_MitigatesLightHitsAndTriggersRiposte()
    {
        var (player, _, duelist) = SetupArenaWithEnemy(EnemyArchetypeId.ForestSwordsman, 2.0f);
        yield return null;
        duelist.AlertFromZone(player);

        duelist.ForceEnterActiveGuard(2.5f);
        Assert.IsTrue(duelist.IsInActiveGuard, "Duelist must enter ActiveGuard stance.");

        float hpBefore = duelist.HP;
        duelist.TakeCombatHit(Vector3.forward, 3f, 20f, 10f, isHeavy: false, isAvoidCounter: false);
        float hpLoss1 = hpBefore - duelist.HP;
        Assert.Less(hpLoss1, 10f, "Active Guard must mitigate light strike HP damage (~30% chip).");
        Assert.IsTrue(duelist.IsInActiveGuard, "First light strike should stay in Active Guard.");

        // Second light strike triggers instant Blade Riposte (5 inch punch)!
        duelist.TakeCombatHit(Vector3.forward, 3f, 20f, 10f, isHeavy: false, isAvoidCounter: false);
        yield return null;

        Assert.GreaterOrEqual(duelist.GuardRiposteCount, 1, "Second blocked light hit must trigger Blade Riposte.");
        Assert.AreEqual("duelist_guard_riposte", duelist.CurrentPatternId);
        Assert.AreEqual(DesertEnemyController.AIState.Windup, duelist.CurrentState);
    }

    [UnityTest]
    public IEnumerator Duelist_ActiveGuard_ShattersOnHeavyStrikeWithBonusStructure()
    {
        var (player, _, duelist) = SetupArenaWithEnemy(EnemyArchetypeId.SunDuelist, 2.0f);
        yield return null;
        duelist.AlertFromZone(player);

        duelist.ForceEnterActiveGuard(2.5f);
        float structBefore = duelist.Structure;

        // Heavy strike shatters Active Guard with +38 bonus Structure!
        duelist.TakeCombatHit(Vector3.forward, 6f, 22f, 14f, isHeavy: true, isAvoidCounter: false);
        yield return null;

        Assert.GreaterOrEqual(duelist.GuardShatterCount, 1, "Heavy attack must shatter Duelist Active Guard.");
        Assert.IsFalse(duelist.IsInActiveGuard, "Duelist must exit Active Guard when shattered.");
        Assert.GreaterOrEqual(duelist.Structure - structBefore, 38f, "Guard Shatter must deal >= 38 Structure damage.");
    }

    [UnityTest]
    public IEnumerator Duelist_CrescentBladeWave_SpawnsWideWaveProjectile()
    {
        var (player, _, duelist) = SetupArenaWithEnemy(EnemyArchetypeId.ForestSwordsman, 5.2f);
        yield return null;

        duelist.AlertFromZone(player);
        duelist.ForceTriggerSkillNow(player);

        float wait = 1.8f;
        EnemySkillProjectile spawnedWave = null;
        while (wait > 0f && spawnedWave == null)
        {
            wait -= Time.deltaTime;
            spawnedWave = Object.FindObjectsByType<EnemySkillProjectile>(FindObjectsInactive.Exclude)
                .FirstOrDefault(p => p.SkillKind == EnemySkillKind.CrescentBladeWave);
            yield return null;
        }

        Assert.IsNotNull(spawnedWave, "CrescentBladeWave skill must spawn a 3D CrescentBladeWave projectile.");
        Assert.AreEqual(EnemySkillKind.CrescentBladeWave, duelist.LastCastSkill);
        Assert.GreaterOrEqual(duelist.SkillCastCount, 1);
    }

    [UnityTest]
    public IEnumerator Enforcer_HyperArmor_ResistsLightInterrupt_AndParryOpensLongPunish()
    {
        var (player, _, brute) = SetupArenaWithEnemy(EnemyArchetypeId.ForestBrute, 2.4f);
        yield return null;

        brute.AlertFromZone(player);
        brute.ForceNextPattern("enforcer_seismic_slam");

        float wait = 1.2f;
        while (wait > 0f && !brute.IsHyperArmorActive)
        {
            wait -= Time.deltaTime;
            yield return null;
        }

        Assert.IsTrue(brute.IsHyperArmorActive, "Brute Seismic Slam must activate Hyper-Armor during Windup.");

        // Light strike must NOT interrupt Hyper-Armor into HitStun!
        float hpBefore = brute.HP;
        brute.TakeCombatHit(Vector3.forward, 4f, 15f, 8f, isHeavy: false, isAvoidCounter: false);
        Assert.Less(brute.HP, hpBefore, "Light strike still deals HP damage through Hyper-Armor.");
        Assert.AreNotEqual(DesertEnemyController.AIState.HitStun, brute.CurrentState,
            "Hyper-Armor must prevent light strike flinch interrupt.");

        // Perfect Parry breaks right through Hyper-Armor into extended 1.5s Parried punish window!
        brute.TakeParryStagger(Vector3.forward);
        Assert.AreEqual(DesertEnemyController.AIState.Parried, brute.CurrentState);
        Assert.GreaterOrEqual(brute.ParryStaggerCount, 1);

        yield return new WaitForSeconds(0.95f);
        Assert.AreEqual(DesertEnemyController.AIState.Parried, brute.CurrentState,
            "Elite Parried stagger must remain open past 0.95s (1.5s punish window).");
    }

    [UnityTest]
    public IEnumerator Enforcer_SeismicShadeBreakerSlam_EmitsShockwaveAndGuardCrushShove()
    {
        var (player, _, enforcer) = SetupArenaWithEnemy(EnemyArchetypeId.SolarEnforcer, 2.8f);
        yield return null;

        // 1. Verify Guard-Crush multiplier on PlayerController passive block (hold guard past 0.22s parry window)
        float structStart = player.Structure;
        player.SetTestInputs(Vector2.zero, sprint: false, guard: true);
        yield return new WaitForSeconds(0.32f);
        player.ReceiveEnemyAttack(enforcer.transform, 12f, enforcer, AttackHeight.HighMid, 20f, isGuardCrush: true);
        float structGain = player.Structure - structStart;
        player.ClearTestInputOverride();

        Assert.GreaterOrEqual(structGain, 32f,
            $"Guard-Crush shove against passive block must deal heightened Structure drain (~1.65x = ~39.6; got {structGain:0.0}).");

        // 2. Trigger Seismic Shade-Breaker Slam and verify Guard-Crush flag + expanding 3.2m Shockwave Ring VFX
        enforcer.AlertFromZone(player);
        enforcer.ForceTriggerSkillNow(player);

        bool sawGuardCrush = false;
        EnemyShockwaveRingVFX spawnedRing = null;
        float wait = 2.4f;
        while (wait > 0f && (spawnedRing == null || enforcer.LastCastSkill == EnemySkillKind.None))
        {
            wait -= Time.deltaTime;
            if (enforcer.IsCurrentStepGuardCrush) sawGuardCrush = true;
            if (spawnedRing == null) spawnedRing = Object.FindAnyObjectByType<EnemyShockwaveRingVFX>();
            yield return null;
        }

        Assert.IsTrue(sawGuardCrush, "SeismicShadeBreakerSlam must flag IsCurrentStepGuardCrush.");
        Assert.AreEqual(EnemySkillKind.SeismicShadeBreakerSlam, enforcer.LastCastSkill);
        Assert.IsNotNull(spawnedRing, "SeismicShadeBreakerSlam impact must spawn expanding 3.2m EnemyShockwaveRingVFX.");
    }

    [UnityTest]
    public IEnumerator Stage1EncounterZones_EnforceAttackTokenLimits()
    {
        yield return SceneManager.LoadSceneAsync("Stage1_MountainForest");
        yield return null;

        var zones = Object.FindObjectsByType<EncounterZoneController>(FindObjectsInactive.Exclude);
        Assert.GreaterOrEqual(zones.Length, 6, "Stage 1 must have live EncounterZoneControllers.");
        foreach (var z in zones)
        {
            Assert.LessOrEqual(z.MaxSimultaneousAttackers, 2,
                $"EncounterZone '{z.name}' must cap concurrent attackers <= 2 for fair anti-gank combat.");
        }
    }

    [UnityTest]
    public IEnumerator EnemyArchetypes_OptionalVisualShowcaseCapture()
    {
        bool capture = Environment.GetCommandLineArgs().Contains("-enemyShowcaseCaptures");
        if (!capture)
        {
            yield break;
        }

        yield return SceneManager.LoadSceneAsync("Stage1_MountainForest");
        yield return new WaitForSecondsRealtime(0.4f);

        var cam = Camera.main;
        Assert.IsNotNull(cam);
        var player = Object.FindAnyObjectByType<PlayerController>();
        Assert.IsNotNull(player);

        // Disable ThirdPersonCamera follow temporarily for clean studio framing of each archetype
        var tpc = cam.GetComponent<ThirdPersonCamera>();
        if (tpc != null) tpc.enabled = false;

        string folder = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "UI-Polish", "Enemies");
        Directory.CreateDirectory(folder);

        var enemies = Object.FindObjectsByType<DesertEnemyController>(FindObjectsInactive.Exclude);
        var scout = enemies.FirstOrDefault(e => e.Archetype == EnemyArchetypeId.ForestScout);
        var swordsman = enemies.FirstOrDefault(e => e.Archetype == EnemyArchetypeId.ForestSwordsman);
        var brute = enemies.FirstOrDefault(e => e.Archetype == EnemyArchetypeId.ForestBrute);

        Assert.IsNotNull(scout, "Missing ForestScout in Stage 1 for capture.");
        Assert.IsNotNull(swordsman, "Missing ForestSwordsman in Stage 1 for capture.");
        Assert.IsNotNull(brute, "Missing ForestBrute in Stage 1 for capture.");

        // 1. Capture Scout Twin Daggers + Shadow Fan Kunai
        yield return FrameAndCaptureArchetype(cam, player, scout, folder, "Enemy_01_ForestScout_TwinDaggers_Kunai", triggerSkill: true);
        // 2. Capture Swordsman Steel Sword + Active Guard & Crescent Blade Wave
        yield return FrameAndCaptureArchetype(cam, player, swordsman, folder, "Enemy_02_ForestSwordsman_Sword_BladeWave", triggerSkill: true);
        // 3. Capture Brute Great-Axe + Seismic Shade-Breaker Slam Shockwave
        yield return FrameAndCaptureArchetype(cam, player, brute, folder, "Enemy_03_ForestBrute_GreatAxe_SeismicSlam", triggerSkill: true);

        if (tpc != null) tpc.enabled = true;
    }

    private static IEnumerator FrameAndCaptureArchetype(
        Camera cam, PlayerController player, DesertEnemyController enemy, string folder, string fileBase, bool triggerSkill)
    {
        Vector3 ePos = enemy.transform.position;
        Vector3 eFwd = enemy.transform.forward;
        eFwd.y = 0f;
        if (eFwd.sqrMagnitude < 0.01f) eFwd = Vector3.forward;
        eFwd.Normalize();

        // Position player in front of enemy so skill aims cleanly toward the camera-left diagonal
        var pcc = player.GetComponent<CharacterController>();
        if (pcc != null) pcc.enabled = false;
        player.transform.position = ePos + eFwd * 4.5f;
        if (pcc != null) pcc.enabled = true;
        Physics.SyncTransforms();

        enemy.AlertFromZone(player);
        if (triggerSkill)
        {
            enemy.ForceTriggerSkillNow(player);
        }

        // Wait until skill release moment (so projectile/shockwave VFX is visible in the shot!)
        float wait = 0.85f;
        while (wait > 0f && enemy.SkillCastCount == 0)
        {
            wait -= Time.deltaTime;
            yield return null;
        }
        yield return new WaitForSeconds(0.08f);

        // Hero three-quarter framing showing weapon, character silhouette, and active skill VFX
        Vector3 right = Vector3.Cross(Vector3.up, eFwd).normalized;
        cam.transform.position = ePos + eFwd * 3.6f + right * 2.1f + Vector3.up * 1.95f;
        cam.transform.LookAt(ePos + Vector3.up * 1.05f + eFwd * 0.6f);

        RenderCameraToPng(cam, folder, fileBase);
    }

    private static void RenderCameraToPng(Camera cam, string folder, string fileBase)
    {
        const int width = 1920;
        const int height = 1080;
        var priorTarget = cam.targetTexture;
        var priorActive = RenderTexture.active;
        var rt = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        try
        {
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(folder, fileBase + ".png"), tex.EncodeToPNG());
        }
        finally
        {
            cam.targetTexture = priorTarget;
            RenderTexture.active = priorActive;
            RenderTexture.ReleaseTemporary(rt);
            Object.Destroy(tex);
        }
    }
}
