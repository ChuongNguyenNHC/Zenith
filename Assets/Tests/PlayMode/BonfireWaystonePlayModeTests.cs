using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public sealed class BonfireWaystonePlayModeTests
{
    private string previousSavePath;
    private string previousSettingsPath;
    private string previousSettingsJson;
    private InputSettings.BackgroundBehavior prevBackgroundBehavior;
#if UNITY_EDITOR
    private InputSettings.EditorInputBehaviorInPlayMode prevEditorInputBehavior;
#endif

    [SetUp]
    public void SetUp()
    {
        IntroCutscenePlayer.SkipAutoPlayForTests = true;
        prevBackgroundBehavior = InputSystem.settings.backgroundBehavior;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
        prevEditorInputBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
        InputSystem.settings.editorInputBehaviorInPlayMode =
            InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        previousSettingsPath = GameSettingsService.EditorTestSavePath;
        previousSavePath = ZenithSaveService.EditorTestSavePath;
        GameSettingsService.EditorTestSavePath =
            Path.Combine(Application.temporaryCachePath, "bonfire-settings-" + Guid.NewGuid() + ".json");
        ZenithSaveService.EditorTestSavePath =
            Path.Combine(Application.temporaryCachePath, "bonfire-save-" + Guid.NewGuid() + ".json");
#endif
        previousSettingsJson = GameSettingsService.Data == null ? null : JsonUtility.ToJson(GameSettingsService.Data);
        GameSettingsService.Initialize();
        ZenithSaveService.SuppressAutoSaveForTests = false;
        ZenithSaveService.StartNewCampaign();
        Time.timeScale = 1f;
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        if (WaystoneTeleportUI.Instance != null) WaystoneTeleportUI.Instance.Close();
        if (PauseMenuController.IsPaused && PauseMenuController.Instance != null) PauseMenuController.Instance.Resume();
        PlayerController.CloseActiveInventory();

        ZenithSaveService.SuppressAutoSaveForTests = true;
        ZenithSaveService.DeleteSaveForTests();
        ZenithProgressionState.IsCampaignSession = false;
        ZenithProgressionState.Reset(notify: false);
        BonfireCheckpointService.ResetForNewCampaign();
        PlayerInventoryService.ResetToDefaults(notify: false);
        PlayerSkillService.ResetToDefaults(notify: false);

        if (previousSettingsJson != null && GameSettingsService.Data != null)
        {
            JsonUtility.FromJsonOverwrite(previousSettingsJson, GameSettingsService.Data);
            GameSettingsService.Apply();
        }

        InputSystem.settings.backgroundBehavior = prevBackgroundBehavior;
#if UNITY_EDITOR
        InputSystem.settings.editorInputBehaviorInPlayMode = prevEditorInputBehavior;
        if (!string.IsNullOrEmpty(GameSettingsService.EditorTestSavePath) && File.Exists(GameSettingsService.EditorTestSavePath))
        {
            File.Delete(GameSettingsService.EditorTestSavePath);
        }
        GameSettingsService.EditorTestSavePath = previousSettingsPath;
        ZenithSaveService.EditorTestSavePath = previousSavePath;
#endif
        ZenithSaveService.SuppressAutoSaveForTests = false;
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        yield return null;
    }

    private static IEnumerator LoadScene(string sceneName)
    {
        Time.timeScale = 1f;
        yield return SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
        yield return null;
        yield return null;
    }

    private static IEnumerator WaitUntil(Func<bool> predicate, float timeoutSec = 8f)
    {
        float deadline = Time.realtimeSinceStartup + timeoutSec;
        while (!predicate() && Time.realtimeSinceStartup < deadline)
        {
            yield return null;
        }
        Assert.IsTrue(predicate(), "Timed out waiting for condition.");
    }

    private static void AssertValidInkAndEmberVisuals(BonfireWaystoneInteractable bonfire)
    {
        Assert.IsNotNull(bonfire);
        Assert.IsNotNull(bonfire.Visual, $"Missing BonfireWaystoneVisual on {bonfire.BonfireId}");
        Assert.IsNotNull(bonfire.Visual.FlameParticles, $"Missing FlameParticles on {bonfire.BonfireId}");
        Assert.IsNotNull(bonfire.Visual.EmberParticles, $"Missing EmberParticles on {bonfire.BonfireId}");
        Assert.IsNotNull(bonfire.Visual.BonfireLight, $"Missing PointLight on {bonfire.BonfireId}");
        Assert.AreEqual(LightShadows.None, bonfire.Visual.BonfireLight.shadows,
            $"PointLight on {bonfire.BonfireId} must keep shadows = None.");

        foreach (var rend in bonfire.GetComponentsInChildren<Renderer>(true))
        {
            var mat = rend.sharedMaterial;
            if (mat == null) continue;
            Assert.IsNotNull(mat.shader, $"Null shader on {bonfire.BonfireId}/{rend.name}");
            Assert.AreNotEqual("Hidden/InternalErrorShader", mat.shader.name,
                $"Broken InternalErrorShader on {bonfire.BonfireId}/{rend.name}");
            Assert.IsTrue(mat.shader.isSupported, $"Unsupported shader on {bonfire.BonfireId}/{rend.name}");
        }
    }

    [UnityTest]
    public IEnumerator Stage1_RuntimeBonfires_AttachWithoutSceneEdits_ToHermitageAndLandmarks()
    {
        yield return LoadScene("Stage1_MountainForest");

        string[] expectedIds =
        {
            BonfireCatalog.S1MasterHermitageId,
            "s1_south_pine",
            "s1_riverside",
            "s1_orchard",
            "s1_watchtower",
            "s1_east_ruins",
            "s1_north_pass",
            "s1_grotto",
            BonfireCatalog.S1BossDoorId
        };

        foreach (string id in expectedIds)
        {
            var bonfire = BonfireWaystoneInteractable.FindById(id);
            Assert.IsNotNull(bonfire, $"Expected Stage 1 Bonfire '{id}' to attach at runtime.");
            AssertValidInkAndEmberVisuals(bonfire);
        }

        var hermitage = BonfireWaystoneInteractable.FindById(BonfireCatalog.S1MasterHermitageId);
        var suFu = Object.FindAnyObjectByType<MasterNpcInteractable>();
        Assert.IsNotNull(suFu);
        float distSuFu = Vector3.Distance(
            new Vector3(hermitage.transform.position.x, 0f, hermitage.transform.position.z),
            new Vector3(suFu.transform.position.x, 0f, suFu.transform.position.z));
        Assert.Greater(distSuFu, 3.6f, "Master Hermitage Bonfire must not overlap MasterNpcInteractable.");

        var bossDoor = BonfireWaystoneInteractable.FindById(BonfireCatalog.S1BossDoorId);
        var bossPortal = Object.FindAnyObjectByType<BossArenaPortalInteractable>();
        Assert.IsNotNull(bossPortal);
        float distPortal = Vector3.Distance(
            new Vector3(bossDoor.transform.position.x, 0f, bossDoor.transform.position.z),
            new Vector3(bossPortal.transform.position.x, 0f, bossPortal.transform.position.z));
        Assert.Greater(distPortal, 3.6f, "Stage 1 Boss-door Bonfire must sit clearly beside BossArenaPortal.");
    }

    [UnityTest]
    public IEnumerator Stage2_AndDojo_RuntimeBonfires_AttachCleanly()
    {
        yield return LoadScene("Stage2_SunburnRidge");

        string[] stage2Ids =
        {
            BonfireCatalog.S2SunGateId,
            "s2_z2_waystation",
            "s2_z3_solar_canyon",
            "s2_z4_mirror_ruins",
            "s2_z5_dry_lakebed",
            "s2_z6_sundial_summit",
            BonfireCatalog.S2BossDoorId
        };

        foreach (string id in stage2Ids)
        {
            var bonfire = BonfireWaystoneInteractable.FindById(id);
            Assert.IsNotNull(bonfire, $"Expected Stage 2 Bonfire '{id}' to attach at runtime.");
            AssertValidInkAndEmberVisuals(bonfire);
        }

        yield return LoadScene("ZenithUnity");

        var dojo = BonfireWaystoneInteractable.FindById(BonfireCatalog.DojoMasterId);
        Assert.IsNotNull(dojo, "Expected Dojo Bonfire 'dojo_master' to attach at runtime.");
        AssertValidInkAndEmberVisuals(dojo);

        var suFu = Object.FindAnyObjectByType<MasterNpcInteractable>();
        Assert.IsNotNull(suFu);
        float distSuFu = Vector3.Distance(
            new Vector3(dojo.transform.position.x, 0f, dojo.transform.position.z),
            new Vector3(suFu.transform.position.x, 0f, suFu.transform.position.z));
        Assert.Greater(distSuFu, 3.6f, "Dojo Bonfire must maintain >3.6m clearance from MasterNpcInteractable.");
    }

    [UnityTest]
    public IEnumerator BonfireInteract_Unlocks_RestsHPPostureSunburn_AndDoesNotRespawnDeadEnemies()
    {
        yield return LoadScene("Stage2_SunburnRidge");

        var player = Object.FindAnyObjectByType<PlayerController>();
        var health = player.Health;
        var sunburn = player.Sunburn;
        Assert.IsNotNull(player);
        Assert.IsNotNull(health);
        Assert.IsNotNull(sunburn);

        var enemies = Object.FindObjectsByType<DesertEnemyController>(FindObjectsInactive.Exclude)
            .OrderBy(e => Vector3.Distance(e.transform.position, Vector3.zero))
            .ToArray();
        Assert.GreaterOrEqual(enemies.Length, 2);

        var enemyToKill = enemies[0];
        var distantLivingEnemy = enemies[enemies.Length - 1];
        enemyToKill.TakeCombatHit(Vector3.forward, 0f, 9999f, 0f, true, false);
        yield return null;
        Assert.IsTrue(enemyToKill.IsDead);
        Assert.IsFalse(distantLivingEnemy.IsDead);

        var bonfire = BonfireWaystoneInteractable.FindById("s2_z6_sundial_summit");
        Assert.IsNotNull(bonfire);
        Assert.IsFalse(BonfireCheckpointService.IsUnlocked(bonfire.BonfireId));

        // Clear any enemies near the chosen bonfire so interaction isn't combat-locked
        foreach (var e in enemies)
        {
            if (e != null && !e.IsDead && e != distantLivingEnemy &&
                Vector3.Distance(e.transform.position, bonfire.transform.position) < 15f)
            {
                e.TakeCombatHit(Vector3.forward, 0f, 9999f, 0f, true, false);
            }
        }
        yield return null;

        int livingBeforeRest = Object.FindObjectsByType<DesertEnemyController>(FindObjectsInactive.Include)
            .Count(e => e != null && !e.IsDead);

        bonfire.GetSafeSpawnPose(out Vector3 posePos, out Quaternion poseRot);
        player.WarpToBonfire(posePos, poseRot);
        health.TakeDamage(55f);
        player.ReceiveEnemyAttack(distantLivingEnemy.transform, 0f, distantLivingEnemy, AttackHeight.HighMid, 35f);
        sunburn.SetSunburnForTests(78f);

        Assert.Less(health.HP, health.MaxHP);
        Assert.Greater(player.Structure, 0f);
        Assert.Greater(sunburn.SunburnValue, 0f);

        bool interacted = bonfire.Interact();
        Assert.IsTrue(interacted, "Bonfire rest should succeed when no enemy is aggroed or nearby.");

        Assert.AreEqual(health.MaxHP, health.HP, 0.01f, "Resting must restore full HP.");
        Assert.AreEqual(0f, player.Structure, 0.01f, "Resting must reset Player Structure to 0.");
        Assert.AreEqual(0f, sunburn.SunburnValue, 0.01f, "Resting must reset Stage 2 Sunburn heat.");
        Assert.IsTrue(BonfireCheckpointService.IsUnlocked(bonfire.BonfireId));
        Assert.AreEqual(bonfire.BonfireId, BonfireCheckpointService.ActiveBonfireId);
        Assert.IsTrue(enemyToKill.IsDead, "Resting at Bonfire MUST NEVER respawn dead enemies.");

        int livingAfterRest = Object.FindObjectsByType<DesertEnemyController>(FindObjectsInactive.Include)
            .Count(e => e != null && !e.IsDead);
        Assert.AreEqual(livingBeforeRest, livingAfterRest, "Living enemy count must not change after resting.");
    }

    [UnityTest]
    public IEnumerator BonfireCombatLockout_BlocksRestAndTeleport_WhenEnemyAggroedOrNearby()
    {
        yield return LoadScene("Stage2_SunburnRidge");

        var player = Object.FindAnyObjectByType<PlayerController>();
        var health = player.Health;
        var bonfire = BonfireWaystoneInteractable.FindById(BonfireCatalog.S2SunGateId);
        Assert.IsNotNull(bonfire);

        var enemy = Object.FindObjectsByType<DesertEnemyController>(FindObjectsInactive.Exclude).First();
        Assert.IsNotNull(enemy);

        bonfire.GetSafeSpawnPose(out Vector3 posePos, out Quaternion poseRot);
        player.WarpToBonfire(posePos, poseRot);
        health.TakeDamage(40f);

        // Place living enemy right beside player (inside 10m lockout radius)
        var ec = enemy.GetComponent<CharacterController>();
        if (ec != null) ec.enabled = false;
        enemy.transform.position = posePos + Vector3.right * 4.5f;
        if (ec != null) ec.enabled = true;
        Physics.SyncTransforms();

        Assert.IsTrue(BonfireCheckpointService.IsInteractionBlocked(out string lockReason),
            "Nearby living enemy must trigger Bonfire combat lockout.");
        Assert.IsFalse(string.IsNullOrEmpty(lockReason));
        Assert.IsFalse(bonfire.Interact(), "Interact must fail while combat-locked.");
        Assert.IsFalse(WaystoneTeleportUI.IsOpen, "WaystoneTeleportUI must stay closed during combat lockout.");
        Assert.Less(health.HP, health.MaxHP, "Combat-locked Bonfire must not heal player.");

        // Defeat that enemy -> lockout clears
        enemy.TakeCombatHit(Vector3.forward, 0f, 9999f, 0f, true, false);
        yield return null;

        // Also ensure no other enemy in Zone 1 is within 10m
        foreach (var other in Object.FindObjectsByType<DesertEnemyController>(FindObjectsInactive.Exclude))
        {
            if (other != null && !other.IsDead &&
                Vector3.Distance(other.transform.position, posePos) <= 12f)
            {
                other.TakeCombatHit(Vector3.forward, 0f, 9999f, 0f, true, false);
            }
        }
        yield return null;

        Assert.IsFalse(BonfireCheckpointService.IsInteractionBlocked(out _));
        Assert.IsTrue(bonfire.Interact(), "Interact must succeed once threat is cleared.");
        Assert.AreEqual(health.MaxHP, health.HP, 0.01f);
        Assert.IsTrue(WaystoneTeleportUI.IsOpen);
    }

    [UnityTest]
    public IEnumerator WaystoneTeleportUI_BilingualInkStyle_NoGoldBorders_AndTeleportsSameAndCrossScene()
    {
        yield return LoadScene("Stage1_MountainForest");

        BonfireCheckpointService.UnlockBonfire("s1_south_pine", notify: false);
        BonfireCheckpointService.UnlockBonfire(BonfireCatalog.DojoMasterId, notify: false);

        var startBonfire = BonfireWaystoneInteractable.FindById(BonfireCatalog.S1MasterHermitageId);
        Assert.IsNotNull(startBonfire);
        startBonfire.GetSafeSpawnPose(out Vector3 startPos, out Quaternion startRot);
        var player = Object.FindAnyObjectByType<PlayerController>();
        player.WarpToBonfire(startPos, startRot);

        Assert.IsTrue(startBonfire.Interact());
        Assert.IsTrue(WaystoneTeleportUI.IsOpen);
        var ui = WaystoneTeleportUI.Instance;
        Assert.IsNotNull(ui);

        // VI check
        GameSettingsService.Data.languageCode = "vi";
        GameSettingsService.Apply();
        yield return null;
        Assert.IsTrue(ui.TitleText.text.Contains("CỔ BI"));
        AssertNoGoldBordersOrStageSpoilers(ui.gameObject);

        // EN check
        GameSettingsService.Data.languageCode = "en";
        GameSettingsService.Apply();
        yield return null;
        Assert.IsTrue(ui.TitleText.text.Contains("WAYSTONE"));
        AssertNoGoldBordersOrStageSpoilers(ui.gameObject);

        // Locked destination must not be interactable
        var lockedBtn = ui.GetDestinationButton("s1_watchtower");
        Assert.IsNotNull(lockedBtn);
        Assert.IsFalse(lockedBtn.interactable, "Locked Bonfire destination must remain disabled.");

        // Same-scene teleport to South Pine
        var southPineBtn = ui.GetDestinationButton("s1_south_pine");
        Assert.IsNotNull(southPineBtn);
        Assert.IsTrue(southPineBtn.interactable);
        southPineBtn.onClick.Invoke();
        ui.TeleportButton.onClick.Invoke();
        yield return null;

        Assert.IsFalse(WaystoneTeleportUI.IsOpen);
        var southPine = BonfireWaystoneInteractable.FindById("s1_south_pine");
        float distSouth = Vector3.Distance(
            new Vector3(player.transform.position.x, 0f, player.transform.position.z),
            new Vector3(southPine.transform.position.x, 0f, southPine.transform.position.z));
        Assert.Less(distSouth, 4.0f, "Same-scene Waystone teleport must place player beside target Bonfire.");

        // Clear any enemies within lockout radius around South Pine before cross-scene Waystone fast travel
        foreach (var e in Object.FindObjectsByType<DesertEnemyController>(FindObjectsInactive.Exclude))
        {
            if (e != null && !e.IsDead && Vector3.Distance(e.transform.position, southPine.transform.position) <= 14f)
            {
                e.TakeCombatHit(Vector3.forward, 0f, 9999f, 0f, true, false);
            }
        }
        yield return null;

        // Cross-scene teleport to Master's Dojo keeping IsCampaignSession true
        Assert.IsTrue(BonfireCheckpointService.TryTeleportTo(BonfireCatalog.DojoMasterId));
        yield return WaitUntil(() => SceneManager.GetActiveScene().name == "ZenithUnity");
        yield return null;

        Assert.IsTrue(ZenithProgressionState.IsCampaignSession,
            "Campaign Waystone travel to Master's Dojo must preserve campaign session state.");
        var dojoPlayer = Object.FindAnyObjectByType<PlayerController>();
        var dojoBonfire = BonfireWaystoneInteractable.FindById(BonfireCatalog.DojoMasterId);
        Assert.IsNotNull(dojoPlayer);
        Assert.IsNotNull(dojoBonfire);
        float distDojo = Vector3.Distance(
            new Vector3(dojoPlayer.transform.position.x, 0f, dojoPlayer.transform.position.z),
            new Vector3(dojoBonfire.transform.position.x, 0f, dojoBonfire.transform.position.z));
        Assert.Less(distDojo, 4.0f, "Cross-scene Waystone teleport must spawn player beside Dojo Bonfire.");
    }

    [UnityTest]
    public IEnumerator OutsideDeath_RevivesAtNearestActivatedBonfire_PreservingDeadEnemies()
    {
        yield return LoadScene("Stage2_SunburnRidge");

        var player = Object.FindAnyObjectByType<PlayerController>();
        var health = player.Health;
        PlayerDeathOverlayUI.TryAttachForActiveScene();
        Assert.IsNotNull(PlayerDeathOverlayUI.Instance);

        BonfireCheckpointService.UnlockBonfire(BonfireCatalog.S2SunGateId, notify: false);
        BonfireCheckpointService.UnlockBonfire("s2_z5_dry_lakebed", notify: false);

        var deadEnemy = Object.FindObjectsByType<DesertEnemyController>(FindObjectsInactive.Exclude).First();
        deadEnemy.TakeCombatHit(Vector3.forward, 0f, 9999f, 0f, true, false);
        yield return null;
        Assert.IsTrue(deadEnemy.IsDead);

        var lakeBonfire = BonfireWaystoneInteractable.FindById("s2_z5_dry_lakebed");
        Assert.IsNotNull(lakeBonfire);
        player.WarpToBonfire(lakeBonfire.transform.position + Vector3.forward * 6f, Quaternion.identity);

        health.TakeDamage(999f);
        Assert.IsTrue(health.IsDead);
        yield return new WaitForSecondsRealtime(0.85f);

        Assert.IsTrue(PlayerDeathOverlayUI.Instance.IsModalVisible);
        AssertNoGoldBordersOrStageSpoilers(PlayerDeathOverlayUI.Instance.gameObject);

        PlayerDeathOverlayUI.Instance.ReviveAtNearestBonfire();
        yield return null;

        Assert.IsFalse(health.IsDead);
        Assert.AreEqual(health.MaxHP, health.HP, 0.01f);
        Assert.AreEqual(0f, player.Structure, 0.01f);
        Assert.IsFalse(player.HasCollapsedOnDeath);
        Assert.IsFalse(PlayerDeathOverlayUI.Instance.IsModalVisible);
        Assert.AreEqual(1f, Time.timeScale, 0.001f);
        Assert.IsTrue(deadEnemy.IsDead, "Reviving at Bonfire must NOT respawn dead enemies.");

        float distLake = Vector3.Distance(
            new Vector3(player.transform.position.x, 0f, player.transform.position.z),
            new Vector3(lakeBonfire.transform.position.x, 0f, lakeBonfire.transform.position.z));
        Assert.Less(distLake, 4.0f, "Outside death must revive at the nearest activated Bonfire.");
    }

    [UnityTest]
    public IEnumerator BossRoomDeath_RespawnsAtPreBossBonfire_AndResetsBossEncounter()
    {
        yield return LoadScene("Stage2_SunburnRidge");
        BonfireCheckpointService.NotifyEnteringBossArena("Stage2_SunburnRidge", BonfireCatalog.S2BossDoorId);

        yield return LoadScene("LavaBossArena");
        Object.FindAnyObjectByType<BossCinematicDirector>()?.BypassForCombatTests();
        var boss = Object.FindAnyObjectByType<LavaBossController>();
        var health = Object.FindAnyObjectByType<PlayerHealth>();
        var outcome = Object.FindAnyObjectByType<BossOutcomeOverlay>();
        Assert.IsNotNull(boss);
        Assert.IsNotNull(health);
        Assert.IsNotNull(outcome);

        boss.TakeCombatHit(Vector3.forward, 0f, 350f, 0f, true, false);
        Assert.Less(boss.HP, boss.config.maxHP);

        health.TakeDamage(999f);
        yield return WaitUntil(() => outcome.Visible && outcome.panel.gameObject.activeSelf && outcome.panel.alpha > 0.90f);

        Assert.AreEqual(LocalizationService.Get("bossLoss"), outcome.title.text);
        Assert.IsNotNull(outcome.respawnAtBonfire);
        Assert.IsTrue(outcome.respawnAtBonfire.gameObject.activeSelf);

        outcome.respawnAtBonfire.onClick.Invoke();
        yield return WaitUntil(() => SceneManager.GetActiveScene().name == "Stage2_SunburnRidge", 10f);
        yield return null;

        var outsidePlayer = Object.FindAnyObjectByType<PlayerController>();
        var bossDoorBonfire = BonfireWaystoneInteractable.FindById(BonfireCatalog.S2BossDoorId);
        Assert.IsNotNull(outsidePlayer);
        Assert.IsNotNull(bossDoorBonfire);
        Assert.AreEqual(outsidePlayer.Health.MaxHP, outsidePlayer.Health.HP, 0.01f);
        float distGate = Vector3.Distance(
            new Vector3(outsidePlayer.transform.position.x, 0f, outsidePlayer.transform.position.z),
            new Vector3(bossDoorBonfire.transform.position.x, 0f, bossDoorBonfire.transform.position.z));
        Assert.Less(distGate, 4.0f, "Boss-room death must return player to the pre-Boss Bonfire.");

        // Re-entering Boss arena must reset Boss cleanly
        yield return LoadScene("LavaBossArena");
        var resetBoss = Object.FindAnyObjectByType<LavaBossController>();
        Assert.IsNotNull(resetBoss);
        Assert.AreEqual(resetBoss.config.maxHP, resetBoss.HP, 0.01f, "Boss HP must reset cleanly on re-entry.");
    }

    [UnityTest]
    public IEnumerator BonfireSavePersistence_RoundTripsCheckpoints_AndKeepsTrainingIsolation()
    {
        yield return LoadScene("Stage1_MountainForest");

        BonfireCheckpointService.UnlockBonfire("s1_riverside", notify: false);
        BonfireCheckpointService.UnlockBonfire("s1_grotto", notify: false);
        BonfireCheckpointService.SetActiveCheckpoint("s1_grotto", "Stage1_MountainForest", notify: false);

        Assert.IsTrue(ZenithSaveService.SaveCurrentProgress(capturePlayerTransform: true));
        string savedJson = File.ReadAllText(ZenithSaveService.SavePath);

        // Wipe in-memory state
        ZenithSaveService.StartNewCampaign();
        Assert.IsFalse(BonfireCheckpointService.IsUnlocked("s1_grotto"));
        Assert.IsTrue(string.IsNullOrEmpty(BonfireCheckpointService.ActiveBonfireId));

        // Load saved state back
        Assert.IsTrue(ZenithSaveService.LoadSavedProgress(out string loadedScene));
        Assert.AreEqual("Stage1_MountainForest", loadedScene);
        Assert.IsTrue(BonfireCheckpointService.IsUnlocked("s1_riverside"));
        Assert.IsTrue(BonfireCheckpointService.IsUnlocked("s1_grotto"));
        Assert.AreEqual("s1_grotto", BonfireCheckpointService.ActiveBonfireId);

        // Training session must never overwrite disk save
        yield return LoadScene("ZenithUnity");
        ZenithSaveService.PrepareTrainingSession();
        var dojoBonfire = BonfireWaystoneInteractable.FindById(BonfireCatalog.DojoMasterId);
        Assert.IsNotNull(dojoBonfire);
        BonfireCheckpointService.ActivateAndRest(dojoBonfire, showToast: false);
        yield return null;
        yield return null;

        Assert.AreEqual(savedJson, File.ReadAllText(ZenithSaveService.SavePath),
            "Training mode Bonfire interaction must never overwrite campaign save on disk.");
    }

    [UnityTest]
    public IEnumerator WaystoneTeleport_PlayerLandsAboveGroundAndNeverFallsThroughMap()
    {
        ZenithSaveService.StartNewCampaign();
        yield return LoadScene("Stage1_MountainForest");

        foreach (var e in Object.FindObjectsByType<DesertEnemyController>(FindObjectsInactive.Exclude))
        {
            if (e != null && !e.IsDead)
            {
                e.TakeCombatHit(Vector3.forward, 0f, 9999f, 0f, true, false);
            }
        }
        yield return null;

        BonfireCheckpointService.UnlockBonfire("s1_south_pine", notify: false);
        BonfireCheckpointService.UnlockBonfire(BonfireCatalog.DojoMasterId, notify: false);
        var southPine = BonfireWaystoneInteractable.FindById("s1_south_pine");
        Assert.IsNotNull(southPine);

        // 1. Same-scene teleport
        Assert.IsTrue(BonfireCheckpointService.TryTeleportTo("s1_south_pine"));
        yield return null;
        var player = Object.FindAnyObjectByType<PlayerController>();
        Assert.IsNotNull(player);
        float yInitial = player.transform.position.y;
        Assert.GreaterOrEqual(yInitial, southPine.transform.position.y + 0.5f,
            "Teleported player must spawn with feet above ground level, not buried.");

        yield return new WaitForSecondsRealtime(0.55f);
        float yAfterSameScene = player.transform.position.y;
        Assert.IsFalse(player.Health.IsDead, "Player must stay alive after same-scene teleport.");
        Assert.Less(Mathf.Abs(yAfterSameScene - yInitial), 0.75f,
            $"Player fell through ground after same-scene Waystone teleport (y0={yInitial:0.00}, yAfter={yAfterSameScene:0.00}).");

        // 2. Cross-scene teleport to Master's Dojo (ZenithUnity flat courtyard)
        Assert.IsTrue(BonfireCheckpointService.TryTeleportTo(BonfireCatalog.DojoMasterId));
        yield return WaitUntil(() => string.Equals(SceneManager.GetActiveScene().name, "ZenithUnity", StringComparison.OrdinalIgnoreCase), 10f);
        yield return null;

        var dojoPlayer = Object.FindAnyObjectByType<PlayerController>();
        Assert.IsNotNull(dojoPlayer);
        float dojoY0 = dojoPlayer.transform.position.y;
        Assert.GreaterOrEqual(dojoY0, 0.8f, $"Dojo teleport initial Y too low ({dojoY0:0.00}); capsule may clip floor.");

        yield return new WaitForSecondsRealtime(0.55f);
        float dojoYAfter = dojoPlayer.transform.position.y;
        Assert.IsFalse(dojoPlayer.Health.IsDead, "Player must not fall into void on cross-scene Dojo teleport.");
        Assert.GreaterOrEqual(dojoYAfter, 0.5f, $"Player fell through ZenithUnity floor (yAfter={dojoYAfter:0.00}).");
        Assert.LessOrEqual(dojoYAfter, 2.5f);
    }

    private static void AssertNoGoldBordersOrStageSpoilers(GameObject uiRoot)
    {
        foreach (var img in uiRoot.GetComponentsInChildren<Image>(true))
        {
            Color c = img.color;
            bool isGoldOrOrange = c.a > 0.1f && c.r > 0.72f && c.g > 0.42f && c.b < 0.36f;
            Assert.IsFalse(isGoldOrOrange, $"Gold/orange UI color {c} detected on {img.gameObject.name}.");
        }

        foreach (var tmp in uiRoot.GetComponentsInChildren<TMP_Text>(true))
        {
            Assert.IsNotNull(tmp.font, $"Missing TMP_FontAsset on {tmp.gameObject.name}");
            string txt = tmp.text ?? string.Empty;
            Assert.IsFalse(txt.IndexOf("Stage 1", StringComparison.OrdinalIgnoreCase) >= 0, $"Spoiler/stage label in {txt}");
            Assert.IsFalse(txt.IndexOf("Stage 2", StringComparison.OrdinalIgnoreCase) >= 0, $"Spoiler/stage label in {txt}");
            Assert.IsFalse(txt.IndexOf("Màn 1", StringComparison.OrdinalIgnoreCase) >= 0, $"Spoiler/stage label in {txt}");
            Assert.IsFalse(txt.IndexOf("Màn 2", StringComparison.OrdinalIgnoreCase) >= 0, $"Spoiler/stage label in {txt}");
        }
    }
}
