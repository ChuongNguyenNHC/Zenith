using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public sealed class ZenithAscensionStrikePlayModeTests
{
    private bool previousSkipAutoPlay;
    private string previousSettingsPath;
    private string previousSettingsJson;
    private float previousTimeScale;

    [SetUp]
    public void SetUp()
    {
        previousSkipAutoPlay = IntroCutscenePlayer.SkipAutoPlayForTests;
        IntroCutscenePlayer.SkipAutoPlayForTests = true;
        previousTimeScale = Time.timeScale;
        Time.timeScale = 1f;

#if UNITY_EDITOR
        previousSettingsPath = GameSettingsService.EditorTestSavePath;
        GameSettingsService.EditorTestSavePath =
            Path.Combine(Application.temporaryCachePath, "zenith-ascension-settings-" + Guid.NewGuid() + ".json");
#endif
        if (GameSettingsService.Data == null)
        {
            GameSettingsService.Initialize();
        }
        previousSettingsJson = GameSettingsService.Data != null ? JsonUtility.ToJson(GameSettingsService.Data) : null;
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        if (PauseMenuController.IsPaused && PauseMenuController.Instance != null)
        {
            PauseMenuController.Instance.Resume();
        }
        PlayerController.CloseActiveInventory();

        PlayerInventoryService.ResetToDefaults(notify: false);
        PlayerSkillService.ResetToDefaults(notify: false);

        if (previousSettingsJson != null && GameSettingsService.Data != null)
        {
            JsonUtility.FromJsonOverwrite(previousSettingsJson, GameSettingsService.Data);
            GameSettingsService.Apply();
        }

#if UNITY_EDITOR
        if (!string.IsNullOrEmpty(GameSettingsService.EditorTestSavePath) && File.Exists(GameSettingsService.EditorTestSavePath))
        {
            File.Delete(GameSettingsService.EditorTestSavePath);
        }
        GameSettingsService.EditorTestSavePath = previousSettingsPath;
#endif
        IntroCutscenePlayer.SkipAutoPlayForTests = previousSkipAutoPlay;
        Time.timeScale = previousTimeScale;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        yield return null;
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        if (SceneManager.GetActiveScene().name == "Stage1_MountainForest")
        {
            SceneManager.LoadScene("MainMenu");
        }
    }

    private static IEnumerator LoadAndResolvePlayer(string sceneName, Action<PlayerController> onLoaded)
    {
        Time.timeScale = 1f;
        yield return SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
        yield return null;

        if (sceneName == "LavaBossArena")
        {
            Object.FindAnyObjectByType<BossCinematicDirector>()?.BypassForCombatTests();
            var boss = Object.FindAnyObjectByType<LavaBossController>();
            if (boss != null)
            {
                boss.enabled = false;
            }
        }

        float timeout = 12f;
        PlayerController player = null;
        while (timeout > 0f)
        {
            player = Object.FindAnyObjectByType<PlayerController>();
            if (player != null && !player.IsCinematicLocked)
            {
                break;
            }
            timeout -= Time.unscaledDeltaTime;
            yield return null;
        }

        yield return null;
        Assert.IsNotNull(player, $"PlayerController not found in scene '{sceneName}'.");
        Assert.IsFalse(player.IsCinematicLocked, $"PlayerController remained cinematically locked in '{sceneName}'.");
        onLoaded?.Invoke(player);
    }

    private static IEnumerator PerformPerfectParry(PlayerController player)
    {
        player.SetTestInputs(Vector2.zero, false, false);
        yield return null;
        player.SetTestInputs(Vector2.zero, false, true);
        Assert.IsTrue(player.IsParryWindowActive, "Guard input must open parry window.");
        player.ReceiveEnemyAttack(null, 0f, null, AttackHeight.HighMid, 0f);
        player.SetTestInputs(Vector2.zero, false, false);
        yield return null;
    }

    private static IEnumerator PerformPerfectAvoid(PlayerController player)
    {
        player.SetTestInputs(Vector2.zero, false, true);
        player.TriggerAvoid(AvoidDirection.Down);
        Assert.IsTrue(player.IsAvoiding, "TriggerAvoid must enter Avoiding state.");
        player.ReceiveEnemyAttack(null, 0f, null, AttackHeight.HighMid, 0f);

        float timeout = 2.0f;
        while (player.IsAvoiding && timeout > 0f)
        {
            timeout -= Time.deltaTime;
            yield return null;
        }
        player.SetTestInputs(Vector2.zero, false, false);
        yield return null;
    }

    [UnityTest]
    public IEnumerator Stage1_ScorchedEdgeParry_TriggersAscensionAndVentsSunburnHeat()
    {
        PlayerController player = null;
        yield return LoadAndResolvePlayer("Stage1_MountainForest", p => player = p);

        var strike = player.GetComponent<ZenithAscensionStrikeController>();
        Assert.IsNotNull(strike, "ZenithAscensionStrikeController must auto-attach in Stage1_MountainForest.");
        Assert.AreEqual(1, Object.FindObjectsByType<ZenithAscensionStrikeController>(FindObjectsInactive.Include).Length,
            "Exactly one ZenithAscensionStrikeController should exist without duplicates.");

        var sunburn = player.Sunburn;
        Assert.IsNotNull(sunburn, "Stage 1 player must have PlayerSunburnController.");
        Assert.IsTrue(sunburn.IsActive, "Stage 1 Sunburn must be active.");

        // 1. Parry in Stable tier must NOT trigger Ascension Strike or build ArenaChargeCount
        sunburn.SetSunburnForTests(15f, SunburnTier.Stable);
        yield return PerformPerfectParry(player);
        Assert.AreEqual(0, strike.TriggerCount, "Parry in Stable tier must not trigger Thiên Đỉnh Quyền.");
        Assert.AreEqual(0, strike.ArenaChargeCount, "Sunburn-active mode must not accumulate Arena charges.");
        Assert.IsFalse(strike.IsAscensionEmpowered);

        // 2. Parry in ScorchedEdge must trigger Thiên Đỉnh Quyền and vent Sunburn heat via public cooling API
        sunburn.SetSunburnForTests(72f, SunburnTier.ScorchedEdge);
        Assert.AreEqual(SunburnTier.ScorchedEdge, sunburn.CurrentTier);

        yield return PerformPerfectParry(player);

        Assert.AreEqual(1, strike.TriggerCount, "Parry at ScorchedEdge must trigger Thiên Đỉnh Quyền.");
        Assert.AreEqual(0, strike.ArenaChargeCount);
        Assert.IsTrue(strike.IsAscensionEmpowered, "Triggering must open 4.0s IsAscensionEmpowered window.");
        Assert.IsTrue(player.HasCritCounterBuff, "Triggering must call player.GrantCritCounter().");
        Assert.IsTrue(strike.IsBannerVisible, "Triggering must show calligraphic flash overlay.");
        Assert.Less(sunburn.SunburnValue, 50f, "Sunburn heat must vent below ScorchedEdge threshold.");
        Assert.AreEqual(SunburnTier.Stable, sunburn.CurrentTier, "Venting must return Sunburn tier to Stable.");
        Assert.IsTrue(sunburn.IsCooled, "Cooling API must apply brief Cooled relief.");
    }

    [UnityTest]
    public IEnumerator Arena_ThreeParryOrAvoidCharges_TriggersAscensionAndResetsChargeCount()
    {
        PlayerController player = null;
        yield return LoadAndResolvePlayer("LavaBossArena", p => player = p);

        var strike = player.GetComponent<ZenithAscensionStrikeController>();
        Assert.IsNotNull(strike, "ZenithAscensionStrikeController must auto-attach in LavaBossArena.");
        Assert.AreEqual(1, Object.FindObjectsByType<ZenithAscensionStrikeController>(FindObjectsInactive.Include).Length,
            "Exactly one ZenithAscensionStrikeController should exist without duplicates.");
        Assert.IsTrue(player.Sunburn == null || !player.Sunburn.IsActive,
            "LavaBossArena must run in Non-Sunburn mode.");

        // Charge 1: Parry
        yield return PerformPerfectParry(player);
        Assert.AreEqual(1, strike.ArenaChargeCount);
        Assert.AreEqual(0, strike.TriggerCount);
        Assert.IsFalse(strike.IsAscensionEmpowered);

        // Charge 2: Perfect Avoid
        yield return PerformPerfectAvoid(player);
        Assert.AreEqual(2, strike.ArenaChargeCount);
        Assert.AreEqual(0, strike.TriggerCount);
        Assert.IsFalse(strike.IsAscensionEmpowered);

        // Charge 3: Parry -> triggers Ascension Strike and resets ArenaChargeCount to 0
        yield return PerformPerfectParry(player);
        Assert.AreEqual(1, strike.TriggerCount, "3rd charge must trigger Thiên Đỉnh Quyền.");
        Assert.AreEqual(0, strike.ArenaChargeCount, "ArenaChargeCount must reset to 0 after triggering.");
        Assert.IsTrue(strike.IsAscensionEmpowered);
        Assert.IsTrue(player.HasCritCounterBuff);
        Assert.IsTrue(strike.IsBannerVisible);
        Assert.IsNotNull(GameObject.Find("ZenithAscensionEmberBurst"), "Vermilion ember burst should spawn around player.");

        yield return new WaitForSecondsRealtime(1.35f);
        Assert.IsNull(GameObject.Find("ZenithAscensionEmberBurst"), "Ember burst must auto-destroy after ~1.2s.");
    }

    [UnityTest]
    public IEnumerator CalligraphicBanner_ShowsViEnText_FadesOut_AndDisablesAllRaycasts()
    {
        PlayerController player = null;
        yield return LoadAndResolvePlayer("ZenithUnity", p => player = p);

        var strike = player.GetComponent<ZenithAscensionStrikeController>();
        Assert.IsNotNull(strike, "ZenithAscensionStrikeController must auto-attach in ZenithUnity.");
        Assert.AreEqual(1, Object.FindObjectsByType<ZenithAscensionStrikeController>(FindObjectsInactive.Include).Length);

        // 1. Vietnamese banner text ("THIÊN ĐỈNH")
        GameSettingsService.Data.languageCode = "vi";
        GameSettingsService.Apply();

        for (int i = 0; i < ZenithAscensionStrikeController.ArenaChargesRequired; i++)
        {
            yield return PerformPerfectParry(player);
        }

        Assert.AreEqual(1, strike.TriggerCount);
        Assert.IsTrue(strike.IsBannerVisible);
        Assert.AreEqual("THIÊN ĐỈNH", strike.LastBannerText);

        Assert.IsNotNull(strike.BannerCanvas);
        Assert.IsNotNull(strike.BannerCanvasGroup);
        Assert.IsFalse(strike.BannerCanvasGroup.blocksRaycasts, "Banner CanvasGroup must have blocksRaycasts == false.");
        Assert.IsFalse(strike.BannerCanvasGroup.interactable, "Banner CanvasGroup must have interactable == false.");

        var graphics = strike.BannerCanvas.GetComponentsInChildren<Graphic>(true);
        Assert.GreaterOrEqual(graphics.Length, 3, "Calligraphic overlay should render ink/crimson/text graphics.");
        for (int i = 0; i < graphics.Length; i++)
        {
            Assert.IsFalse(graphics[i].raycastTarget, $"Graphic '{graphics[i].name}' must have raycastTarget == false.");
        }

        // Wait for 0.08s fade in + 0.55s hold + 0.35s fade out (0.98s total)
        yield return new WaitForSecondsRealtime(1.15f);
        Assert.IsFalse(strike.IsBannerVisible, "Banner must fade out cleanly after ~0.98s.");
        Assert.AreEqual(0f, strike.BannerCanvasGroup.alpha, 0.01f);

        // 2. English banner text ("ZENITH")
        GameSettingsService.Data.languageCode = "en";
        GameSettingsService.Apply();

        for (int i = 0; i < ZenithAscensionStrikeController.ArenaChargesRequired; i++)
        {
            yield return PerformPerfectParry(player);
        }

        Assert.AreEqual(2, strike.TriggerCount);
        Assert.IsTrue(strike.IsBannerVisible);
        Assert.AreEqual("ZENITH", strike.LastBannerText);
    }

    [UnityTest]
    public IEnumerator OnDestroy_UnsubscribesEventsAndCleansUpOverlayAndBursts()
    {
        PlayerController player = null;
        yield return LoadAndResolvePlayer("ZenithUnity", p => player = p);

        var strike = player.GetComponent<ZenithAscensionStrikeController>();
        Assert.IsNotNull(strike);

        for (int i = 0; i < ZenithAscensionStrikeController.ArenaChargesRequired; i++)
        {
            yield return PerformPerfectParry(player);
        }

        Assert.IsNotNull(strike.BannerCanvas);
        GameObject bannerGo = strike.BannerCanvas.gameObject;
        GameObject burstGo = GameObject.Find("ZenithAscensionEmberBurst");
        Assert.IsNotNull(burstGo);

        Object.Destroy(strike);
        yield return null;

        Assert.IsTrue(bannerGo == null, "OnDestroy must destroy banner canvas GameObject.");
        Assert.IsTrue(burstGo == null, "OnDestroy must destroy any active ember burst GameObjects.");

        int parriesBefore = player.ParriesLanded;
        yield return PerformPerfectParry(player);
        Assert.AreEqual(parriesBefore + 1, player.ParriesLanded,
            "PlayerController parry handling must remain intact after controller teardown.");
    }
}
