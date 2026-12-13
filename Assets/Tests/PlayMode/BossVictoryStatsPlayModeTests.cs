using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public sealed class BossVictoryStatsPlayModeTests
{
    private LavaBossController boss;
    private PlayerController player;
    private PlayerHealth health;
    private BossOutcomeOverlay outcome;
    private string previousLanguageCode;

    [SetUp]
    public void SaveSettings()
    {
        previousLanguageCode = GameSettingsService.Data != null ? GameSettingsService.Data.languageCode : "vi";
    }

    [TearDown]
    public void RestoreState()
    {
        Time.timeScale = 1f;
        if (GameSettingsService.Data != null && !string.IsNullOrEmpty(previousLanguageCode))
        {
            GameSettingsService.Data.languageCode = previousLanguageCode;
            GameSettingsService.Apply();
        }
    }

    private IEnumerator LoadArena()
    {
        Time.timeScale = 1f;
        yield return SceneManager.LoadSceneAsync("LavaBossArena");
        yield return null;
        Object.FindAnyObjectByType<BossCinematicDirector>()?.BypassForCombatTests();
        var hud = Object.FindAnyObjectByType<BossHUDController>();
        Assert.IsNotNull(hud);
        boss = hud.boss;
        player = hud.player;
        health = hud.health;
        outcome = Object.FindAnyObjectByType<BossOutcomeOverlay>();
        Assert.IsNotNull(boss);
        Assert.IsNotNull(player);
        Assert.IsNotNull(health);
        Assert.IsNotNull(outcome);
    }

    private void BringBossClose()
    {
        var cc = boss.GetComponent<CharacterController>();
        cc.enabled = false;
        Vector3 direction = Quaternion.AngleAxis(26f, Vector3.up) * player.transform.forward;
        Vector3 pos = player.transform.position + direction * 1.55f;
        boss.transform.position = new Vector3(pos.x, 0.02f, pos.z);
        boss.transform.rotation = Quaternion.LookRotation(-direction);
        cc.enabled = true;
    }

    private void TriggerPerfectParry()
    {
        player.SetTestInputs(Vector2.zero, false, true);
        player.ReceiveEnemyAttack(boss.transform, 5f, boss, AttackHeight.HighMid, 16f);
        player.SetTestInputs(Vector2.zero, false, false);
    }

    private void TriggerPerfectAvoid()
    {
        player.TriggerAvoid(AvoidDirection.Down);
        player.ReceiveEnemyAttack(boss.transform, 5f, boss, AttackHeight.HighMid, 16f);
    }

    private void TriggerStructureBreak()
    {
        float needed = boss.config.maxStructure - boss.Structure + 5f;
        boss.TakeCombatHit(Vector3.forward, 5f, 0f, needed, true, false);
    }

    private static IEnumerator Until(Func<bool> condition, float timeout = 6f)
    {
        float deadline = Time.realtimeSinceStartup + timeout;
        while (!condition() && Time.realtimeSinceStartup < deadline)
            yield return null;
        Assert.IsTrue(condition(), "Timed out waiting for boss victory stats test condition.");
    }

    private static Rect GetScreenRect(RectTransform rt)
    {
        var corners = new Vector3[4];
        rt.GetWorldCorners(corners);
        float minX = Mathf.Min(corners[0].x, corners[1].x, corners[2].x, corners[3].x);
        float maxX = Mathf.Max(corners[0].x, corners[1].x, corners[2].x, corners[3].x);
        float minY = Mathf.Min(corners[0].y, corners[1].y, corners[2].y, corners[3].y);
        float maxY = Mathf.Max(corners[0].y, corners[1].y, corners[2].y, corners[3].y);
        return Rect.MinMaxRect(minX, minY, maxX, maxY);
    }

    private static void AssertNoOverlap(RectTransform a, RectTransform b, string labelA, string labelB)
    {
        Assert.IsNotNull(a, labelA);
        Assert.IsNotNull(b, labelB);
        Rect rectA = GetScreenRect(a);
        Rect rectB = GetScreenRect(b);
        Assert.IsFalse(rectA.Overlaps(rectB),
            $"{labelA} {rectA} must not overlap {labelB} {rectB}.");
    }

    [Test]
    public void RankCalculation_CoversAllSABEdgeCases()
    {
        // S via defense count + time limit (inclusive 6 defense actions, <= 180s)
        Assert.AreEqual("S", BossOutcomeOverlay.ComputeRank(180f, 4, 2, 0));
        Assert.AreEqual("S", BossOutcomeOverlay.ComputeRank(0f, 6, 0, 0));
        // Over 180s with 6 defense and <2 breaks drops to A
        Assert.AreEqual("A", BossOutcomeOverlay.ComputeRank(180.01f, 4, 2, 0));

        // S via >=2 structure breaks + >=4 defense actions (regardless of elapsed time)
        Assert.AreEqual("S", BossOutcomeOverlay.ComputeRank(420f, 2, 2, 2));
        // 2 breaks with only 3 defense actions drops to A
        Assert.AreEqual("A", BossOutcomeOverlay.ComputeRank(420f, 2, 1, 2));

        // A via >=3 defense actions OR >=1 structure break
        Assert.AreEqual("A", BossOutcomeOverlay.ComputeRank(300f, 2, 1, 0));
        Assert.AreEqual("A", BossOutcomeOverlay.ComputeRank(300f, 0, 0, 1));

        // B fallback
        Assert.AreEqual("B", BossOutcomeOverlay.ComputeRank(45f, 1, 1, 0));
        Assert.AreEqual("B", BossOutcomeOverlay.ComputeRank(0f, 0, 0, 0));

        // MM:SS formatting
        Assert.AreEqual("00:00", BossOutcomeOverlay.FormatDuration(0f));
        Assert.AreEqual("00:59", BossOutcomeOverlay.FormatDuration(59.9f));
        Assert.AreEqual("01:00", BossOutcomeOverlay.FormatDuration(60f));
        Assert.AreEqual("03:05", BossOutcomeOverlay.FormatDuration(185f));
    }

    [UnityTest]
    public IEnumerator LiveMetrics_TrackDurationParryAvoidBreak_AndStopOnPauseAndFinish()
    {
        yield return LoadArena();
        BringBossClose();

        yield return new WaitForSeconds(0.18f);
        Assert.Greater(outcome.FightDurationSeconds, 0.10f);

        // Pausing (timeScale == 0) must not advance FightDurationSeconds
        Time.timeScale = 0f;
        float pausedStart = outcome.FightDurationSeconds;
        for (int i = 0; i < 5; i++) yield return null;
        Assert.AreEqual(pausedStart, outcome.FightDurationSeconds, 0.0001f);
        Time.timeScale = 1f;

        TriggerPerfectParry();
        Assert.AreEqual(1, outcome.PerfectParryCount);

        TriggerPerfectAvoid();
        Assert.AreEqual(1, outcome.PerfectAvoidCount);

        TriggerStructureBreak();
        Assert.AreEqual(1, outcome.StructureBreakCount);
        Assert.AreEqual("A", outcome.ComputedRank);

        // Defeat boss and ensure FightDurationSeconds freezes at Win()
        boss.TakeCombatHit(Vector3.forward, 0f, boss.config.maxHP + 1f, 0f, true, false);
        Assert.IsTrue(outcome.Visible);
        float frozenDuration = outcome.FightDurationSeconds;

        yield return Until(() => outcome.panel.gameObject.activeSelf && outcome.panel.alpha >= 0.99f);
        Assert.AreEqual(frozenDuration, outcome.FightDurationSeconds, 0.0001f);
    }

    [UnityTest]
    public IEnumerator VictoryStatsCard_IsVisibleBilingualAndNeverOverlapsTitleOrButtons()
    {
        yield return LoadArena();
        BringBossClose();

        if (GameSettingsService.Data != null)
        {
            GameSettingsService.Data.languageCode = "vi";
            GameSettingsService.Apply();
        }

        // Accumulate 5 parries + 1 avoid + 1 structure break -> S rank
        for (int i = 0; i < 5; i++)
        {
            TriggerPerfectParry();
            yield return null;
        }
        TriggerPerfectAvoid();
        if (boss.State != LavaBossController.Mode.Staggered && outcome.StructureBreakCount == 0)
        {
            TriggerStructureBreak();
        }

        Assert.AreEqual(5, outcome.PerfectParryCount);
        Assert.AreEqual(1, outcome.PerfectAvoidCount);
        Assert.AreEqual(1, outcome.StructureBreakCount);
        Assert.AreEqual("S", outcome.ComputedRank);

        boss.TakeCombatHit(Vector3.forward, 0f, boss.config.maxHP + 1f, 0f, true, false);
        yield return Until(() => outcome.panel.gameObject.activeSelf && outcome.panel.alpha >= 0.99f);

        Assert.IsNotNull(outcome.StatsPanelRoot);
        Assert.IsNotNull(outcome.StatsSummaryText);
        Assert.IsTrue(outcome.StatsPanelRoot.gameObject.activeInHierarchy);
        Assert.IsTrue(outcome.StatsSummaryText.gameObject.activeInHierarchy);

        string expectedTime = BossOutcomeOverlay.FormatDuration(outcome.FightDurationSeconds);
        StringAssert.Contains(expectedTime, outcome.StatsSummaryText.text);
        StringAssert.Contains("THỜI GIAN", outcome.StatsSummaryText.text);
        StringAssert.Contains("PHẢN ĐÒN", outcome.StatsSummaryText.text);
        StringAssert.Contains("NÉ HOÀN HẢO", outcome.StatsSummaryText.text);
        StringAssert.Contains("PHÁ TƯ THẾ", outcome.StatsSummaryText.text);

        // Verify no graphics inside the stats card intercept button clicks
        foreach (var graphic in outcome.StatsPanelRoot.GetComponentsInChildren<Graphic>(true))
        {
            Assert.IsFalse(graphic.raycastTarget, $"{graphic.name} inside StatsPanelRoot must have raycastTarget=false.");
        }

        // Verify zero RectTransform overlap between StatsPanelRoot, title, and action buttons
        Canvas.ForceUpdateCanvases();
        AssertNoOverlap(outcome.StatsPanelRoot, outcome.title.rectTransform, "StatsPanelRoot", "title");
        if (outcome.continueJourney != null)
            AssertNoOverlap(outcome.StatsPanelRoot, outcome.continueJourney.GetComponent<RectTransform>(), "StatsPanelRoot", "continueJourney");
        if (outcome.retry != null)
            AssertNoOverlap(outcome.StatsPanelRoot, outcome.retry.GetComponent<RectTransform>(), "StatsPanelRoot", "retry");
        if (outcome.menu != null)
            AssertNoOverlap(outcome.StatsPanelRoot, outcome.menu.GetComponent<RectTransform>(), "StatsPanelRoot", "menu");

        // Verify dynamic EN language sync while modal is open
        if (GameSettingsService.Data != null)
        {
            GameSettingsService.Data.languageCode = "en";
            GameSettingsService.Apply();
        }
        yield return null;

        Assert.AreEqual(LocalizationService.Get("bossWin"), outcome.title.text);
        StringAssert.Contains(expectedTime, outcome.StatsSummaryText.text);
        StringAssert.Contains("FIGHT TIME", outcome.StatsSummaryText.text);
        StringAssert.Contains("PERFECT PARRY", outcome.StatsSummaryText.text);
        StringAssert.Contains("PERFECT AVOID", outcome.StatsSummaryText.text);
        StringAssert.Contains("STRUCTURE BREAK", outcome.StatsSummaryText.text);
    }

    [UnityTest]
    public IEnumerator DefeatOutcome_KeepsVictoryStatsCardHidden()
    {
        yield return LoadArena();
        BringBossClose();

        TriggerPerfectParry();
        TriggerStructureBreak();
        Assert.AreEqual(1, outcome.PerfectParryCount);
        Assert.AreEqual(1, outcome.StructureBreakCount);

        player.ReceiveUnblockableAoE(boss.transform.position, 100f, 10f);
        Assert.IsTrue(health.IsDead && outcome.Visible);
        Assert.AreEqual(LocalizationService.Get("bossLoss"), outcome.title.text);

        yield return Until(() => outcome.panel.gameObject.activeSelf && outcome.panel.alpha >= 0.99f);

        Assert.IsTrue(outcome.StatsPanelRoot == null || !outcome.StatsPanelRoot.gameObject.activeInHierarchy,
            "Victory stats card must remain hidden on Defeat.");
    }

    [UnityTest]
    public IEnumerator Phase2BossMaterials_StayVisibleAndUseCompiledEmissiveAnchor()
    {
        Material anchor = Resources.Load<Material>("BossVFX/Mat_LavaBoss_Phase2_LitAnchor");
        Assert.IsNotNull(anchor, "Mat_LavaBoss_Phase2_LitAnchor must load from Resources.");
        Assert.IsTrue(anchor.IsKeywordEnabled("_EMISSION"), "Phase 2 anchor must keep _EMISSION enabled.");

        yield return LoadArena();
        BringBossClose();

        boss.TakeCombatHit(Vector3.forward, 0f, boss.config.maxHP * 0.55f, 0f, true, false);
        yield return null;
        yield return null;

        Assert.IsTrue(boss.PhaseTwo, "Boss should enter Phase Two below 50% HP.");
        var renderers = boss.animator.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        Assert.Greater(renderers.Length, 0, "Boss must have SkinnedMeshRenderers.");
        foreach (var r in renderers)
        {
            Assert.IsTrue(r.enabled && r.gameObject.activeInHierarchy, $"{r.name} must stay active/visible in Phase 2.");
            Assert.IsTrue(r.updateWhenOffscreen, $"{r.name} must keep updateWhenOffscreen=true in Phase 2.");
            Assert.IsNotNull(r.sharedMaterial);
            Assert.IsTrue(r.sharedMaterial.shader != null && r.sharedMaterial.shader.isSupported, $"{r.name} shader must be supported.");
            Assert.IsTrue(r.sharedMaterial.IsKeywordEnabled("_EMISSION"), $"{r.name} material must keep _EMISSION enabled.");
        }
    }

    [Test]
    public void DesktopSettings_DefaultToNativeOr1080pPcQuality()
    {
        var fresh = new GameSettingsData();
        fresh.Validate();
        int expectedMaxQuality = Mathf.Max(0, QualitySettings.names.Length - 1);
        Assert.AreEqual(expectedMaxQuality, fresh.qualityLevel, "Desktop settings should default to highest quality (PC).");
        Assert.GreaterOrEqual(fresh.resolutionWidth, 1280, "Default desktop width should not drop to 1024.");
        Assert.GreaterOrEqual(fresh.resolutionHeight, 720, "Default desktop height should not drop to 768.");
    }

    [UnityTest]
    public IEnumerator DefeatOutcome_RetryReloadsArena_WhileRespawnReturnsToWaystone()
    {
        yield return SceneManager.LoadSceneAsync("Stage1_MountainForest");
        yield return null;
        BonfireCheckpointService.NotifyEnteringBossArena("Stage1_MountainForest", BonfireCatalog.S1BossDoorId);

        yield return LoadArena();
        BringBossClose();
        boss.TakeCombatHit(Vector3.forward, 0f, 350f, 0f, true, false);
        Assert.Less(boss.HP, boss.config.maxHP);

        health.TakeDamage(9999f);
        yield return Until(() => outcome.Visible && outcome.panel.gameObject.activeSelf && outcome.panel.alpha >= 0.90f);

        Assert.IsTrue(outcome.retry.gameObject.activeSelf);
        Assert.IsTrue(outcome.respawnAtBonfire.gameObject.activeSelf);
        string retryTxt = outcome.retry.GetComponentInChildren<TMP_Text>(true).text;
        string respawnTxt = outcome.respawnAtBonfire.GetComponentInChildren<TMP_Text>(true).text;
        Assert.AreNotEqual(retryTxt, respawnTxt, "Retry and Return to Waystone buttons must have distinct labels.");

        // Retry Boss must immediately reload LavaBossArena with full Boss HP & full Player HP
        outcome.retry.onClick.Invoke();
        yield return Until(() =>
            SceneManager.GetActiveScene().name == "LavaBossArena" &&
            Object.FindAnyObjectByType<LavaBossController>() != null &&
            Object.FindAnyObjectByType<LavaBossController>() != boss, 10f);
        yield return null;

        Object.FindAnyObjectByType<BossCinematicDirector>()?.BypassForCombatTests();
        var reloadedBoss = Object.FindAnyObjectByType<LavaBossController>();
        var reloadedHealth = Object.FindAnyObjectByType<PlayerHealth>();
        var reloadedOutcome = Object.FindAnyObjectByType<BossOutcomeOverlay>();
        Assert.IsNotNull(reloadedBoss);
        Assert.IsNotNull(reloadedHealth);
        Assert.IsNotNull(reloadedOutcome);
        Assert.AreEqual(reloadedBoss.config.maxHP, reloadedBoss.HP, 0.1f, "Retry Boss must reset Boss HP cleanly.");
        Assert.AreEqual(reloadedHealth.MaxHP, reloadedHealth.HP, 0.1f, "Retry Boss must restore Player HP cleanly.");

        // Return to Waystone must exit LavaBossArena back to Stage1_MountainForest
        reloadedHealth.TakeDamage(9999f);
        yield return Until(() => reloadedOutcome.Visible && reloadedOutcome.panel.gameObject.activeSelf && reloadedOutcome.panel.alpha >= 0.90f);

        reloadedOutcome.respawnAtBonfire.onClick.Invoke();
        yield return Until(() => SceneManager.GetActiveScene().name == "Stage1_MountainForest", 10f);
        yield return null;
        Assert.AreEqual("Stage1_MountainForest", SceneManager.GetActiveScene().name);
    }

    [UnityTest]
    public IEnumerator SettingsBack_RevertsUnsavedChanges_WhileConfirmSaves()
    {
        string prevEditorPath = GameSettingsService.EditorTestSavePath;
        string prevSnapshot = GameSettingsService.Data != null ? JsonUtility.ToJson(GameSettingsService.Data) : null;
        string tempSettingsPath = Path.Combine(Path.GetTempPath(), $"zenith_settings_test_{Guid.NewGuid():N}.json");
        GameSettingsService.EditorTestSavePath = tempSettingsPath;

        try
        {
            GameSettingsService.Data.languageCode = "vi";
            GameSettingsService.Data.mouseSensitivityX = 1.25f;
            GameSettingsService.Apply();

            Time.timeScale = 1f;
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return null;

            var menu = Object.FindAnyObjectByType<MainMenuController>();
            Assert.IsNotNull(menu);
            Assert.IsNotNull(menu.settings);

            // Mutate and cancel with Back -> must revert to pre-open snapshot
            menu.options.onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.28f);
            GameSettingsService.Data.languageCode = "en";
            GameSettingsService.Data.mouseSensitivityX = 3.1f;
            GameSettingsService.Apply();

            menu.settings.back.onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.28f);

            Assert.AreEqual("vi", GameSettingsService.Data.languageCode, "Back must revert unsaved language changes.");
            Assert.AreEqual(1.25f, GameSettingsService.Data.mouseSensitivityX, 0.01f, "Back must revert unsaved sensitivity changes.");
            Assert.IsFalse(File.Exists(tempSettingsPath), "Back must not write canceled settings to disk.");

            // Mutate and Confirm -> must persist changes
            menu.options.onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.28f);
            GameSettingsService.Data.languageCode = "en";
            GameSettingsService.Data.mouseSensitivityX = 2.4f;
            GameSettingsService.Apply();

            menu.settings.confirm.onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.28f);

            Assert.AreEqual("en", GameSettingsService.Data.languageCode);
            Assert.AreEqual(2.4f, GameSettingsService.Data.mouseSensitivityX, 0.01f);
            Assert.IsTrue(File.Exists(tempSettingsPath), "Confirm must persist settings to disk.");
        }
        finally
        {
            GameSettingsService.EditorTestSavePath = prevEditorPath;
            if (!string.IsNullOrEmpty(prevSnapshot) && GameSettingsService.Data != null)
            {
                JsonUtility.FromJsonOverwrite(prevSnapshot, GameSettingsService.Data);
                GameSettingsService.Apply();
            }
            if (File.Exists(tempSettingsPath)) File.Delete(tempSettingsPath);
        }
    }

    [UnityTest]
    public IEnumerator WaystoneUI_DisablesTeleportForCurrentWaystone()
    {
        Time.timeScale = 1f;
        ZenithSaveService.StartNewCampaign();
        yield return SceneManager.LoadSceneAsync("Stage1_MountainForest");
        yield return null;

        BonfireCheckpointService.UnlockBonfire("s1_south_pine", notify: false);
        var startBonfire = BonfireWaystoneInteractable.FindById(BonfireCatalog.S1MasterHermitageId);
        Assert.IsNotNull(startBonfire);
        startBonfire.GetSafeSpawnPose(out Vector3 startPos, out Quaternion startRot);
        var stagePlayer = Object.FindAnyObjectByType<PlayerController>();
        Assert.IsNotNull(stagePlayer);
        stagePlayer.WarpToBonfire(startPos, startRot);

        foreach (var e in Object.FindObjectsByType<DesertEnemyController>(FindObjectsInactive.Exclude))
        {
            if (e != null && !e.IsDead && Vector3.Distance(e.transform.position, startPos) <= 14f)
            {
                e.TakeCombatHit(Vector3.forward, 0f, 9999f, 0f, true, false);
            }
        }
        yield return null;

        Assert.IsTrue(startBonfire.Interact());
        Assert.IsTrue(WaystoneTeleportUI.IsOpen);
        var ui = WaystoneTeleportUI.Instance;
        Assert.IsNotNull(ui);

        try
        {
            Assert.IsTrue(ui.RestButton.interactable, "Rest button must be enabled at an unobstructed Waystone.");
            Assert.IsFalse(ui.TeleportButton.interactable, "Teleport button must be disabled when selecting the current Waystone.");

            var southPineBtn = ui.GetDestinationButton("s1_south_pine");
            Assert.IsNotNull(southPineBtn);
            southPineBtn.onClick.Invoke();
            Assert.IsTrue(ui.TeleportButton.interactable, "Teleport button must enable when selecting another unlocked Waystone.");
        }
        finally
        {
            if (WaystoneTeleportUI.IsOpen) ui.Close();
        }
    }
}
