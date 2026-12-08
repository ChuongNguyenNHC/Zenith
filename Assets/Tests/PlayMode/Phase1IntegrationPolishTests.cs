using System.Collections;
using System.IO;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public class Phase1IntegrationPolishTests
{
    private byte[] settingsFileBefore;
    private string runtimeSettingsBefore;

    [SetUp]
    public void RememberSettings()
    {
#if UNITY_EDITOR
        GameSettingsService.EditorTestSavePath = Path.Combine(
            Application.temporaryCachePath,
            System.Guid.NewGuid() + ".json");
#endif
        settingsFileBefore = File.Exists(GameSettingsService.SavePath)
            ? File.ReadAllBytes(GameSettingsService.SavePath)
            : null;
        runtimeSettingsBefore = JsonUtility.ToJson(GameSettingsService.Data);
        GameSettingsService.Initialize();
    }

    [TearDown]
    public void RestoreSettingsAndTimeScale()
    {
        Time.timeScale = 1f;
        PlayerController.CloseActiveInventory();
        if (PauseMenuController.IsPaused && PauseMenuController.Instance != null)
        {
            PauseMenuController.Instance.Resume();
        }
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (settingsFileBefore != null)
        {
            File.WriteAllBytes(GameSettingsService.SavePath, settingsFileBefore);
        }
        else if (File.Exists(GameSettingsService.SavePath))
        {
            File.Delete(GameSettingsService.SavePath);
        }

        if (!string.IsNullOrEmpty(runtimeSettingsBefore))
        {
            JsonUtility.FromJsonOverwrite(runtimeSettingsBefore, GameSettingsService.Data);
        }
        GameSettingsService.Apply();
#if UNITY_EDITOR
        GameSettingsService.EditorTestSavePath = null;
#endif
    }

    [UnityTest]
    public IEnumerator DojoScene_HasBossArenaPortal_AndArenaStripsPortal()
    {
        yield return SceneManager.LoadSceneAsync("ZenithUnity", LoadSceneMode.Single);
        yield return null;
        yield return null;

        var portal = Object.FindAnyObjectByType<BossArenaPortalInteractable>();
        Assert.IsNotNull(portal, "Training Dojo (ZenithUnity) must contain BossArenaPortalInteractable.");
        Assert.AreEqual("LavaBossArena", portal.TargetSceneName);

        var player = Object.FindAnyObjectByType<PlayerController>();
        Assert.IsNotNull(player);

        var cc = player.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        player.transform.position = portal.transform.position + Vector3.back * 1.1f;
        if (cc != null) cc.enabled = true;

        yield return null;
        yield return null;

        Assert.IsTrue(portal.IsPlayerInRange, "Player near portal threshold should enter interact range.");

        yield return SceneManager.LoadSceneAsync("LavaBossArena", LoadSceneMode.Single);
        yield return null;
        yield return null;

        var arenaPortals = Object.FindObjectsByType<BossArenaPortalInteractable>(FindObjectsSortMode.None);
        Assert.AreEqual(0, arenaPortals.Length, "LavaBossArena must not retain Dojo portal objects.");
    }

    [UnityTest]
    public IEnumerator TabInventory_PausesTimeScale_AndBlocksBossArenaUse()
    {
        yield return SceneManager.LoadSceneAsync("ZenithUnity", LoadSceneMode.Single);
        yield return null;
        yield return null;

        var player = Object.FindAnyObjectByType<PlayerController>();
        Assert.IsNotNull(player);
        Assert.IsFalse(player.IsInBossArena);
        Assert.AreEqual(1f, Time.timeScale, 0.001f);

        player.SetInventoryOpen(true);
        yield return null;

        Assert.IsTrue(player.IsInventoryOpen);
        Assert.IsTrue(InventoryPanelUI.IsVisible, "InventoryPanelUI should become visible when opening Tab inventory.");
        Assert.AreEqual(0f, Time.timeScale, 0.001f, "Opening Tab inventory must pause gameplay timeScale.");

        player.SetInventoryOpen(false);
        yield return null;

        Assert.IsFalse(player.IsInventoryOpen);
        Assert.IsFalse(InventoryPanelUI.IsVisible);
        Assert.AreEqual(1f, Time.timeScale, 0.001f, "Closing Tab inventory must restore gameplay timeScale.");

        var pause = PauseMenuController.Instance;
        Assert.IsNotNull(pause);
        pause.Pause();
        Assert.IsTrue(PauseMenuController.IsPaused);
        Assert.IsFalse(player.CanOpenInventory(), "Inventory must be blocked while Pause Menu is active.");
        pause.Resume();

        yield return SceneManager.LoadSceneAsync("LavaBossArena", LoadSceneMode.Single);
        yield return null;
        yield return null;

        player = Object.FindAnyObjectByType<PlayerController>();
        Assert.IsNotNull(player);
        Assert.IsTrue(player.IsInBossArena, "Player in LavaBossArena must report IsInBossArena = true.");

        player.SetInventoryOpen(true);
        yield return null;

        Assert.IsTrue(player.IsInventoryOpen);
        Assert.AreEqual(0f, Time.timeScale, 0.001f);
        Assert.IsFalse(player.UseItemFromInventory(0), "Direct item use from Tab inventory must be blocked inside LavaBossArena.");

        player.SetInventoryOpen(false);
        Assert.AreEqual(1f, Time.timeScale, 0.001f);
    }

    [UnityTest]
    public IEnumerator SettingsTabs_OpticalFit_AndHudScaleSlider_InViAndEn()
    {
        yield return SceneManager.LoadSceneAsync("MainMenu", LoadSceneMode.Single);
        yield return null;

        var menu = Object.FindAnyObjectByType<MainMenuController>();
        Assert.IsNotNull(menu);
        menu.options.onClick.Invoke();
        yield return new WaitForSecondsRealtime(0.35f);

        Assert.IsNotNull(menu.settings);
        Assert.IsTrue(menu.settings.gameObject.activeInHierarchy);

        foreach (string lang in new[] { "vi", "en" })
        {
            GameSettingsService.Data.languageCode = lang;
            GameSettingsService.Apply();
            yield return null;
            Canvas.ForceUpdateCanvases();

            for (int i = 0; i < menu.settings.tabs.Length; i++)
            {
                RectTransform tabRect = menu.settings.tabs[i].GetComponent<RectTransform>();
                RectTransform contentRow = tabRect.Find("ContentRow") as RectTransform;
                Assert.IsNotNull(contentRow, $"Tab {i} must contain ContentRow for optical centering ({lang}).");

                var label = contentRow.GetComponentInChildren<TextMeshProUGUI>(true);
                Assert.IsNotNull(label, $"Tab {i} missing TMP label ({lang}).");
                label.ForceMeshUpdate(true, true);
                Assert.IsFalse(label.isTextTruncated, $"Tab {i} label '{label.text}' truncated in language '{lang}'.");

                Rect tabScreen = GetWorldRect(tabRect);
                Rect rowScreen = GetWorldRect(contentRow);
                Assert.GreaterOrEqual(rowScreen.xMin, tabScreen.xMin - 1.5f, $"Tab {i} ContentRow overflows left edge ({lang}).");
                Assert.LessOrEqual(rowScreen.xMax, tabScreen.xMax + 1.5f, $"Tab {i} ContentRow overflows right edge ({lang}).");
            }
        }

        menu.settings.ShowTab(3);
        yield return null;

        ZenithSliderControl hudScaleSlider = null;
        foreach (var s in menu.settings.content.GetComponentsInChildren<ZenithSliderControl>(true))
        {
            if (s.slider != null && Mathf.Approximately(s.slider.minValue, 0.7f) && Mathf.Approximately(s.slider.maxValue, 1.35f))
            {
                hudScaleSlider = s;
                break;
            }
        }
        Assert.IsNotNull(hudScaleSlider, "Video settings tab (index 3) must contain the HUD scale slider [0.70 .. 1.35].");

        hudScaleSlider.slider.value = 1.25f;
        yield return null;
        Assert.AreEqual(1.25f, GameSettingsService.Data.hudScale, 0.01f);

        var clamped = new GameSettingsData { hudScale = 0.2f };
        clamped.Validate();
        Assert.AreEqual(0.7f, clamped.hudScale, 0.001f);

        clamped.hudScale = 2.0f;
        clamped.Validate();
        Assert.AreEqual(1.35f, clamped.hudScale, 0.001f);

        clamped.hudScale = 0f;
        clamped.Validate();
        Assert.AreEqual(1f, clamped.hudScale, 0.001f);
    }

    [UnityTest]
    public IEnumerator Localization_SwitchesBossPortalAndNpc_ToEnglish()
    {
        yield return SceneManager.LoadSceneAsync("ZenithUnity", LoadSceneMode.Single);
        yield return null;
        yield return null;

        GameSettingsService.Data.languageCode = "en";
        GameSettingsService.Apply();
        yield return null;

        Assert.AreEqual("MAGMA TITAN", LocalizationService.Get("bossName"));
        Assert.AreEqual("MAGMA TITAN", LocalizationService.Get("cinematicBossName"));
        Assert.AreEqual("Warden of the Crucible", LocalizationService.Get("bossTitle"));
        Assert.AreEqual("Warden of the Crucible", LocalizationService.Get("cinematicBossTitle"));

        var portal = Object.FindAnyObjectByType<BossArenaPortalInteractable>();
        Assert.IsNotNull(portal);
        portal.RefreshLabels();
        Assert.AreEqual("Challenge Lava Boss", portal.CurrentActionDisplay);

        Assert.AreEqual("Master SuFu", LocalizationService.Get("npcMasterName"));
        Assert.AreEqual("Learn Skills", LocalizationService.Get("npcLearnSkill"));
        Assert.AreEqual("Temper Relics", LocalizationService.Get("npcUpgradeRelic"));
        Assert.AreEqual("TEMPER RELICS", LocalizationService.Get("upgTitle"));
    }

    [UnityTest]
    public IEnumerator HudScale_AppliesLiveToGameplayHudAndBossHud_NoOverlapAt130()
    {
        yield return SceneManager.LoadSceneAsync("ZenithUnity", LoadSceneMode.Single);
        yield return null;
        yield return null;

        GameSettingsService.Data.hudScale = 1.3f;
        GameSettingsService.Apply();
        yield return null;
        Canvas.ForceUpdateCanvases();

        var gameplayHud = Object.FindAnyObjectByType<ZenithGameplayHUD>();
        Assert.IsNotNull(gameplayHud, "ZenithGameplayHUD should exist in ZenithUnity.");
        Assert.IsNotNull(gameplayHud.VitalsRect);
        Assert.IsNotNull(gameplayHud.QuickItemsRect);
        Assert.AreEqual(1.3f, gameplayHud.VitalsRect.localScale.x, 0.01f);
        Assert.AreEqual(1.3f, gameplayHud.QuickItemsRect.localScale.x, 0.01f);

        Rect vitalsRect = GetWorldRect(gameplayHud.VitalsRect);
        Rect quickItemsRect = GetWorldRect(gameplayHud.QuickItemsRect);
        Assert.IsFalse(vitalsRect.Overlaps(quickItemsRect), "Bottom-left vitals and bottom-right quick-items must not overlap at 130% HUD scale.");

        yield return SceneManager.LoadSceneAsync("LavaBossArena", LoadSceneMode.Single);
        yield return null;
        yield return null;

        BossHUDController bossHud = Object.FindAnyObjectByType<BossHUDController>();
        float deadline = Time.realtimeSinceStartup + 2f;
        while (bossHud == null && Time.realtimeSinceStartup < deadline)
        {
            yield return null;
            bossHud = Object.FindAnyObjectByType<BossHUDController>();
        }

        Assert.IsNotNull(bossHud, "BossHUDController should be present in LavaBossArena.");
        Assert.IsNotNull(bossHud.PlayerVitalityRect, "BossHUDController.PlayerVitalityRect must be resolved.");
        Assert.AreEqual(1.3f, bossHud.PlayerVitalityRect.localScale.x, 0.01f);
    }

    private static Rect GetWorldRect(RectTransform rt)
    {
        var corners = new Vector3[4];
        rt.GetWorldCorners(corners);
        float minX = Mathf.Min(corners[0].x, corners[2].x);
        float maxX = Mathf.Max(corners[0].x, corners[2].x);
        float minY = Mathf.Min(corners[0].y, corners[2].y);
        float maxY = Mathf.Max(corners[0].y, corners[2].y);
        return Rect.MinMaxRect(minX, minY, maxX, maxY);
    }
}
