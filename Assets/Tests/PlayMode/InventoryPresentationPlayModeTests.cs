using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public sealed class InventoryPresentationPlayModeTests
{
    PlayerController player;
    InventoryPanelUI inventory;
    string oldSettingsPath, oldSettingsJson;

    [UnitySetUp]
    public IEnumerator Load()
    {
#if UNITY_EDITOR
        oldSettingsPath = GameSettingsService.EditorTestSavePath;
#endif
        oldSettingsJson = GameSettingsService.Data == null ? null : JsonUtility.ToJson(GameSettingsService.Data);
#if UNITY_EDITOR
        GameSettingsService.EditorTestSavePath = Path.Combine(Application.temporaryCachePath, "inventory-presentation-" + Guid.NewGuid() + ".json");
#endif
        GameSettingsService.Initialize();
        PlayerInventoryService.ResetToDefaults(false);
        PlayerSkillService.ResetToDefaults(false);
        Time.timeScale = 1;
        yield return SceneManager.LoadSceneAsync("ZenithUnity");
        yield return null;
        player = Object.FindAnyObjectByType<PlayerController>();
        inventory = InventoryPanelUI.EnsureInstance();
        player.SetTestInputs(Vector2.zero, false, false);
        player.SetInventoryOpen(true);
        yield return new WaitForSecondsRealtime(.2f);
        Assert.IsTrue(player.IsInventoryOpen && InventoryPanelUI.IsVisible, "Inventory must be open before reviewing its presentation.");
    }

    [TearDown]
    public void Restore()
    {
        PlayerController.CloseActiveInventory();
        Time.timeScale = 1;
        PlayerInventoryService.ResetToDefaults(false);
        PlayerSkillService.ResetToDefaults(false);
        if (oldSettingsJson != null) JsonUtility.FromJsonOverwrite(oldSettingsJson, GameSettingsService.Data);
#if UNITY_EDITOR
        GameSettingsService.EditorTestSavePath = oldSettingsPath;
#endif
        GameSettingsService.Apply();
    }

    [UnityTest]
    public IEnumerator AccessoryAndSkillSelectionKeepActionsAndTextInsideTheirPanels()
    {
        foreach (string language in new[] { "vi", "en" })
        {
            PlayerInventoryService.ResetToDefaults(false);
            GameSettingsService.Data.languageCode = language;
            GameSettingsService.Apply();
            inventory.SelectTab(InventoryPanelUI.InventoryTab.Items, false);
            for (int index = 0; index < PlayerInventoryService.Accessories.Count; index++)
            {
                inventory.SelectAccessory(index);
                yield return null;
                CheckText("TabBody_Items/RightDetail/DetailCard/Name");
                CheckText("TabBody_Items/RightDetail/DetailCard/Status");
                CheckText("TabBody_Items/RightDetail/DetailCard/Passives");
                CheckText("TabBody_Items/RightDetail/DetailCard/BtnEquip/Label");
            }
            PlayerInventoryService.GrantLoot(new LootPayload { unlockAccessoryId = "tiger_beads" }, "Layout test", ChestTier.Common);
            Assert.IsTrue(PlayerInventoryService.TryEquipAccessory("jade_pendant", out _));
            Assert.IsTrue(PlayerInventoryService.TryEquipAccessory("ember_bracer", out _));
            inventory.SelectAccessory(PlayerInventoryService.FindAccessoryIndex("tiger_beads"));
            yield return null;
            CheckText("TabBody_Items/RightDetail/DetailCard/BtnEquip/Label");
            Assert.IsFalse(inventory.TryToggleEquipSelected(), "Visual changes must preserve the two-relic equipment limit.");
            Assert.IsTrue(PlayerSkillService.TryLearnSkill("five_inch_punch", out _));
            inventory.SelectTab(InventoryPanelUI.InventoryTab.Skills, false);
            for (int index = 0; index < PlayerSkillService.AllSkills.Count; index++)
            {
                inventory.SelectSkill(index);
                yield return null;
                CheckText("TabBody_Skills/SkillsRightPanel/SkillDetailCard/Name");
                CheckText("TabBody_Skills/SkillsRightPanel/SkillDetailCard/Desc");
                CheckText("TabBody_Skills/SkillsRightPanel/SkillDetailCard/QuickActionBtn/Label");
            }
            PlayerSkillService.ResetToDefaults(false);
        }
        Assert.AreEqual(0, Time.timeScale, "Presentation changes must keep the inventory pause contract.");
    }

    void CheckText(string path)
    {
        Canvas.ForceUpdateCanvases();
        var root = inventory.transform.Find("InventoryCanvas/WindowContent");
        var text = root.Find(path)?.GetComponent<TMP_Text>();
        Assert.IsNotNull(text, path);
        text.ForceMeshUpdate(true, true);
        Assert.IsFalse(text.isTextTruncated, "Text clipped: " + path + ": " + text.text);
        Assert.LessOrEqual(text.preferredHeight, text.rectTransform.rect.height + 2, "Text needs more vertical room: " + path);
    }

    [UnityTest]
    public IEnumerator CaptureInventoryPresentationWhenRequested()
    {
        var args = Environment.GetCommandLineArgs();
        if (!args.Contains("-inventoryPresentationCaptures")) yield break;
        int stageIndex = Array.IndexOf(args, "-presentationStage");
        string stage = stageIndex >= 0 && stageIndex + 1 < args.Length ? args[stageIndex + 1] : "After";
        Assert.IsTrue(stage == "Before" || stage == "After");
        string folder = Path.Combine(Application.dataPath, "../Logs/UI-Polish", stage);
        Directory.CreateDirectory(folder);
        foreach (string language in new[] { "vi", "en" })
        {
            GameSettingsService.Data.languageCode = language;
            GameSettingsService.Apply();
            inventory.SelectTab(InventoryPanelUI.InventoryTab.Items, false);
            inventory.SelectAccessory(0);
            yield return null;
            yield return Capture(folder, "Inventory_" + language, 1920, 1080);
            inventory.SelectAccessory(5);
            yield return null;
            yield return Capture(folder, "RelicLocked_" + language, 1280, 720);
            PlayerSkillService.TryLearnSkill("five_inch_punch", out _);
            inventory.SelectTab(InventoryPanelUI.InventoryTab.Skills, false);
            inventory.SelectSkill(0);
            yield return null;
            yield return Capture(folder, "Skills_" + language, 1920, 1080);
            inventory.SelectSkill(5);
            yield return null;
            yield return Capture(folder, "SkillLocked_" + language, 1280, 720);
            PlayerSkillService.ResetToDefaults(false);
        }
    }

    IEnumerator Capture(string folder, string name, int width, int height)
    {
        var camera = Camera.main;
        // Inventory, toast and gameplay HUD share one owner in the dojo scene.
        var canvas = inventory.transform.Find("InventoryCanvas").GetComponent<Canvas>();
        var scaler = canvas.GetComponent<CanvasScaler>();
        var mode = canvas.renderMode;
        var priorCamera = canvas.worldCamera;
        float plane = canvas.planeDistance, scale = canvas.scaleFactor;
        bool scalerEnabled = scaler.enabled;
        var priorTarget = camera.targetTexture;
        var priorActive = RenderTexture.active;
        var target = RenderTexture.GetTemporary(width, height, 24);
        var pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = target;
            scaler.enabled = false;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = camera.nearClipPlane + .1f;
            canvas.scaleFactor = width / 1920f;
            yield return null;
            Canvas.ForceUpdateCanvases();
            Assert.IsTrue(InventoryPanelUI.IsVisible && canvas.isActiveAndEnabled);
            Assert.AreEqual(1, canvas.GetComponent<CanvasGroup>().alpha, .001f);
            if (inventory.ActiveTab == InventoryPanelUI.InventoryTab.Items)
            {
                CheckText("TabBody_Items/RightDetail/DetailCard/Name");
                CheckText("TabBody_Items/RightDetail/DetailCard/Passives");
            }
            else
            {
                CheckText("TabBody_Skills/SkillsRightPanel/SkillDetailCard/Name");
                CheckText("TabBody_Skills/SkillsRightPanel/SkillDetailCard/Desc");
            }
            Debug.Log($"Inventory capture {name}: canvas={canvas.name}, rect={((RectTransform)canvas.transform).rect}, scale={canvas.scaleFactor}, mode={canvas.renderMode}, camera={camera.name}, alpha={canvas.GetComponent<CanvasGroup>().alpha}");
            camera.Render();
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            pixels.Apply();
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), pixels.EncodeToPNG());
        }
        finally
        {
            canvas.renderMode = mode;
            canvas.worldCamera = priorCamera;
            canvas.planeDistance = plane;
            canvas.scaleFactor = scale;
            scaler.enabled = scalerEnabled;
            camera.targetTexture = priorTarget;
            RenderTexture.active = priorActive;
            RenderTexture.ReleaseTemporary(target);
            Object.Destroy(pixels);
        }
    }

    [UnityTest]
    public IEnumerator ItemIconRendererLoadsAllSevenArtSprites()
    {
        yield return null;
        string[] paths =
        {
            "UI/Icons/Icon_Item_Poultice",
            "UI/Icons/Icon_Item_FocusTea",
            "UI/Icons/Icon_Item_IronTonic",
            "UI/Icons/Icon_Item_Kunai",
            "UI/Icons/Icon_Stone_Tier1",
            "UI/Icons/Icon_Stone_Tier2",
            "UI/Icons/Icon_Stone_Tier3",
        };
        for (int i = 0; i < paths.Length; i++)
        {
            Sprite sp = Resources.Load<Sprite>(paths[i]);
            Assert.IsNotNull(sp, $"Expected HUD/Inventory artwork sprite at Resources/{paths[i]}.");
            Assert.Greater(sp.rect.width, 0f, $"Sprite {paths[i]} has empty rect.");
        }
    }

    [UnityTest]
    public IEnumerator CaptureGameplayHudWhenRequested()
    {
        var args = Environment.GetCommandLineArgs();
        if (!args.Contains("-inventoryPresentationCaptures")) yield break;

        GameSettingsService.Initialize();
        string priorLang = GameSettingsService.Data != null ? GameSettingsService.Data.languageCode : "vi";
        try
        {
            yield return SceneManager.LoadSceneAsync("ZenithUnity");
            float timeout = 12f;
            while ((ZenithGameplayHUD.Instance == null || Camera.main == null) && timeout > 0f)
            {
                timeout -= Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.IsNotNull(ZenithGameplayHUD.Instance, "ZenithGameplayHUD.Instance missing in ZenithUnity.");
            Assert.IsNotNull(Camera.main, "Camera.main missing in ZenithUnity.");

            var hud = ZenithGameplayHUD.Instance;
            var canvas = hud.GetComponentInChildren<Canvas>(true);
            Assert.IsNotNull(canvas, "GameplayHudCanvas not found.");
            var cam = Camera.main;

            string folder = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "UI-Polish", "GameplayHUD");
            Directory.CreateDirectory(folder);

            // 1. VI Empty Relic Sockets (validates Roman numerals I/II, CỔ VẬT [Tab], Obsidian VitalsBacking, enlarged top-left hint, 4 consumables)
            PlayerInventoryService.ResetToDefaults(true);
            GameSettingsService.Data.languageCode = "vi";
            GameSettingsService.Apply();
            hud.RefreshInventoryVisuals();
            yield return null;
            yield return null;
            CaptureHudCanvasToPng(canvas, cam, folder, "GameplayHUD_Dojo_EmptyRelics_vi");

            // 2. VI Equipped Relics + Gold
            PlayerInventoryService.AddResources(3250, 2, 1, 1);
            PlayerInventoryService.TryUnlockAccessory("jade_pendant", true);
            PlayerInventoryService.TryUnlockAccessory("iron_gourd", true);
            PlayerInventoryService.TryEquipAccessory("jade_pendant", out _);
            PlayerInventoryService.TryEquipAccessory("iron_gourd", out _);
            hud.RefreshInventoryVisuals();
            yield return null;
            yield return null;
            CaptureHudCanvasToPng(canvas, cam, folder, "GameplayHUD_Dojo_Equipped_vi");

            // 3. EN Equipped Relics + English HUD labels
            GameSettingsService.Data.languageCode = "en";
            GameSettingsService.Apply();
            hud.RefreshInventoryVisuals();
            yield return null;
            yield return null;
            CaptureHudCanvasToPng(canvas, cam, folder, "GameplayHUD_Dojo_Equipped_en");
        }
        finally
        {
            if (GameSettingsService.Data != null)
            {
                GameSettingsService.Data.languageCode = priorLang;
                GameSettingsService.Apply();
            }
            PlayerInventoryService.ResetToDefaults(true);
        }
    }

    private static void CaptureHudCanvasToPng(Canvas canvas, Camera camera, string folder, string name)
    {
        const int width = 1920;
        const int height = 1080;

        var mode = canvas.renderMode;
        var priorCamera = canvas.worldCamera;
        var plane = canvas.planeDistance;
        var scale = canvas.scaleFactor;
        var scaler = canvas.GetComponent<CanvasScaler>();
        bool scalerEnabled = scaler != null && scaler.enabled;
        var priorTarget = camera.targetTexture;
        var priorActive = RenderTexture.active;

        var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
        var pixels = new Texture2D(width, height, TextureFormat.RGBA32, false);
        try
        {
            if (scaler != null) scaler.enabled = false;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 1.0f;
            canvas.scaleFactor = 1.0f;
            Canvas.ForceUpdateCanvases();

            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            pixels.Apply();
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), pixels.EncodeToPNG());
        }
        finally
        {
            canvas.renderMode = mode;
            canvas.worldCamera = priorCamera;
            canvas.planeDistance = plane;
            canvas.scaleFactor = scale;
            if (scaler != null) scaler.enabled = scalerEnabled;
            camera.targetTexture = priorTarget;
            RenderTexture.active = priorActive;
            RenderTexture.ReleaseTemporary(target);
            Object.Destroy(pixels);
        }
    }
}
