using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public sealed class QuestSaveAndMasterStoryPlayModeTests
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
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        previousSettingsPath = GameSettingsService.EditorTestSavePath;
        previousSavePath = ZenithSaveService.EditorTestSavePath;
        GameSettingsService.EditorTestSavePath = Path.Combine(Application.temporaryCachePath, "qsm-settings-" + Guid.NewGuid() + ".json");
        ZenithSaveService.EditorTestSavePath = Path.Combine(Application.temporaryCachePath, "qsm-save-" + Guid.NewGuid() + ".json");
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
        foreach (var upgrade in Object.FindObjectsByType<AccessoryUpgradeUI>(FindObjectsInactive.Include)) upgrade.Close();
        foreach (var dialogue in Object.FindObjectsByType<MasterNpcDialogueUI>(FindObjectsInactive.Include)) dialogue.CloseDialogue();
        PlayerController.CloseActiveInventory();
        if (PauseMenuController.IsPaused) PauseMenuController.Instance.Resume();

        ZenithSaveService.DeleteSaveForTests();
        ZenithSaveService.SuppressAutoSaveForTests = false;
        ZenithProgressionState.IsCampaignSession = false;
        ZenithProgressionState.Reset(notify: false);
        PlayerInventoryService.ResetToDefaults(notify: false);
        PlayerSkillService.ResetToDefaults(notify: false);

        if (previousSettingsJson != null) JsonUtility.FromJsonOverwrite(previousSettingsJson, GameSettingsService.Data);
        InputSystem.settings.backgroundBehavior = prevBackgroundBehavior;
#if UNITY_EDITOR
        InputSystem.settings.editorInputBehaviorInPlayMode = prevEditorInputBehavior;
        GameSettingsService.EditorTestSavePath = previousSettingsPath;
        ZenithSaveService.EditorTestSavePath = previousSavePath;
#endif
        GameSettingsService.Apply();
        IntroCutscenePlayer.SkipAutoPlayForTests = false;
        Time.timeScale = 1f;
        yield return null;
    }

    private static IEnumerator Load(string sceneName)
    {
        Time.timeScale = 1f;
        yield return SceneManager.LoadSceneAsync(sceneName);
        yield return null;
    }

    private struct CanvasRestore
    {
        public Canvas Canvas;
        public RenderMode Mode;
        public Camera WorldCamera;
        public float PlaneDistance;
        public float ScaleFactor;
    }

    private static IEnumerator CaptureIfRequested(string name)
    {
        if (!Array.Exists(Environment.GetCommandLineArgs(), a => a == "-zenithQuestSaveCaptures")) yield break;
        string folder = Path.GetFullPath("Logs/UI-QuestSave");
        Directory.CreateDirectory(folder);
        yield return new WaitForSecondsRealtime(0.22f);

        var cam = Camera.main;
        if (cam == null) cam = Object.FindAnyObjectByType<Camera>();
        if (cam == null) yield break;

        var overlays = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)
            .Where(c => c.isActiveAndEnabled && c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay)
            .OrderByDescending(c => c.sortingOrder)
            .ToArray();

        var restores = new List<CanvasRestore>(overlays.Length);
        var rt = RenderTexture.GetTemporary(1280, 720, 24);
        var prevRt = RenderTexture.active;
        var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        try
        {
            for (int i = 0; i < overlays.Length; i++)
            {
                var c = overlays[i];
                restores.Add(new CanvasRestore
                {
                    Canvas = c,
                    Mode = c.renderMode,
                    WorldCamera = c.worldCamera,
                    PlaneDistance = c.planeDistance,
                    ScaleFactor = c.scaleFactor
                });
                c.renderMode = RenderMode.ScreenSpaceCamera;
                c.worldCamera = cam;
                c.planeDistance = cam.nearClipPlane + 0.08f + i * 0.01f;
            }
            Canvas.ForceUpdateCanvases();
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), tex.EncodeToPNG());
        }
        finally
        {
            cam.targetTexture = null;
            for (int i = 0; i < restores.Count; i++)
            {
                var r = restores[i];
                if (r.Canvas != null)
                {
                    r.Canvas.renderMode = r.Mode;
                    r.Canvas.worldCamera = r.WorldCamera;
                    r.Canvas.planeDistance = r.PlaneDistance;
                    r.Canvas.scaleFactor = r.ScaleFactor;
                }
            }
            Canvas.ForceUpdateCanvases();
            RenderTexture.active = prevRt;
            RenderTexture.ReleaseTemporary(rt);
            Object.Destroy(tex);
        }
    }

    [UnityTest]
    public IEnumerator NewCampaign_StartsWithZeroRelics_AndMasterStoryGrantsJadePendantAndScroll()
    {
        ZenithSaveService.StartNewCampaign();
        Assert.AreEqual(0, PlayerInventoryService.OwnedAccessoryCount, "New Campaign must start with 0 owned relics.");
        Assert.AreEqual(0, PlayerInventoryService.EquippedCount, "New Campaign must start with 0 equipped relics.");
        Assert.AreEqual(350, PlayerInventoryService.Gold, "New Campaign should start with humble starting gold.");

        yield return Load("Stage1_MountainForest");

        var tracker = Object.FindAnyObjectByType<ZenithQuestTrackerUI>();
        Assert.IsNotNull(tracker, "Quest Tracker HUD must spawn in Stage1.");
        Assert.AreEqual(1, tracker.CurrentStepIndex, "Step 1 must remain Master SuFu until dialogue is completed.");

        var dialogue = Object.FindAnyObjectByType<MasterNpcDialogueUI>();
        Assert.IsNotNull(dialogue, "MasterNpcDialogueUI must exist in Stage1.");

        dialogue.OpenDialogue();
        yield return null;
        Assert.IsTrue(MasterNpcDialogueUI.IsOpen);
        Assert.IsTrue(dialogue.IsInStorySequence, "First talk with Master SuFu in Stage1 must start the 4-page opening story.");
        // Finish typewriter on Page 1 immediately so full story line is legible in screenshot
        dialogue.AdvanceStoryOrComplete();
        yield return CaptureIfRequested("01_MasterStory_Stage1");

        // Advance through all 4 pages cleanly (finish typewriter + advance for each)
        for (int safety = 0; safety < 16 && dialogue.IsInStorySequence; safety++)
        {
            dialogue.AdvanceStoryOrComplete();
            yield return null;
        }

        Assert.IsFalse(dialogue.IsInStorySequence, "Completing 4 story pages must return to Master choice menu.");
        Assert.IsTrue(ZenithProgressionState.HasSpokenToMasterStory, "Story completion flag must be set.");
        Assert.IsTrue(ZenithProgressionState.HasKeyItem(ZenithProgressionState.KeyItemZenithScroll), "Master SuFu must gift the Zenith Bamboo Scroll.");
        Assert.IsTrue(PlayerInventoryService.FindAccessory("jade_pendant").isOwned, "Master SuFu must gift Jade Serenity Pendant.");
        Assert.AreEqual(2, tracker.CurrentStepIndex, "Quest Tracker must advance to Step 2 (Equip Jade Pendant).");

        dialogue.CloseDialogue();
        yield return null;
    }

    [UnityTest]
    public IEnumerator QuestJournal_OpensViaJKey_SwitchesTabs_AndTracksSelectedQuest()
    {
        yield return Load("Stage1_MountainForest");

        var player = Object.FindAnyObjectByType<PlayerController>();
        Assert.IsNotNull(player);

        var keyboard = InputSystem.AddDevice<Keyboard>();
        try
        {
            keyboard.MakeCurrent();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.J));
            yield return null;

            Assert.IsTrue(player.IsInventoryOpen && InventoryPanelUI.IsVisible, "Pressing [J] must open the journal overlay.");
            Assert.AreEqual(InventoryPanelUI.InventoryTab.Quests, InventoryPanelUI.Instance.ActiveTab, "Pressing [J] must land directly on the Quests tab.");

            yield return CaptureIfRequested("02_QuestJournal_Tab");

            // Select Side Exploration Quest (index 1) and track it
            InventoryPanelUI.Instance.SelectQuest(1);
            InventoryPanelUI.Instance.TrackSelectedQuest();
            yield return null;

            Assert.AreEqual(ZenithProgressionState.QuestSideRelics, ZenithProgressionState.TrackedQuestId);
            var tracker = Object.FindAnyObjectByType<ZenithQuestTrackerUI>();
            Assert.IsTrue(tracker.CurrentQuestTitle.Contains("[J]"), "Quest card header should expose [J] shortcut.");
            Assert.IsTrue(tracker.CurrentObjectiveText.Contains("0/4"), "Tracking exploration quest must show chest progress.");

            // Press [J] again to close cleanly
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.J));
            yield return null;

            Assert.IsFalse(player.IsInventoryOpen, "Pressing [J] while viewing Quests must close the overlay.");
        }
        finally
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            InputSystem.Update();
            InputSystem.RemoveDevice(keyboard);
        }
    }

    [UnityTest]
    public IEnumerator BagTab_ShowsConsumablesStonesAndKeyItems_SeparatelyFromRelics()
    {
        ZenithProgressionState.MarkSpokenToMasterStory();
        yield return Load("Stage1_MountainForest");

        var player = Object.FindAnyObjectByType<PlayerController>();
        InventoryPanelUI.RequestInitialTab(InventoryPanelUI.InventoryTab.Items);
        player.SetInventoryOpen(true);
        yield return null;

        var ui = InventoryPanelUI.Instance;
        Assert.IsNotNull(ui);
        Assert.IsTrue(ui.transform.Find("InventoryCanvas/WindowContent/TabBody_Items/CenterAccessories/EquippedLoadoutRow") != null);
        Assert.IsTrue(ui.transform.Find("InventoryCanvas/WindowContent/TabBody_Bag") != null);
        Assert.IsTrue(ui.transform.Find("InventoryCanvas/WindowContent/TabBody_Quests") != null);
        yield return CaptureIfRequested("03_RelicsTab_Clean");

        ui.SelectTab(InventoryPanelUI.InventoryTab.Bag, playAudio: false);
        yield return null;
        ui.SelectBagItem(2, 0); // Select Zenith Bamboo Scroll key item
        yield return null;

        var keyName = ui.transform.Find("InventoryCanvas/WindowContent/TabBody_Bag/BagRightDetail/BagDetailCard/Name")?.GetComponent<TMP_Text>();
        Assert.IsNotNull(keyName);
        Assert.IsTrue(keyName.text.Contains("CUỘN TRÚC") || keyName.text.Contains("ZENITH BAMBOO SCROLL"),
            "Bag detail card must display unlocked Zenith Bamboo Scroll: " + keyName.text);

        yield return CaptureIfRequested("04_BagTab_KeyItem");
        player.SetInventoryOpen(false);
    }

    [UnityTest]
    public IEnumerator SaveAndLoad_RoundTripsInventorySkillsProgressionAndScene()
    {
        yield return Load("Stage1_MountainForest");

        var player = Object.FindAnyObjectByType<PlayerController>();
        Assert.IsNotNull(player);

        // Mutate progression, relics, resources, skills & position
        ZenithProgressionState.MarkSpokenToMasterStory();
        ZenithProgressionState.SetTrackedQuest(ZenithProgressionState.QuestSideMastery);
        PlayerInventoryService.GrantLoot(new LootPayload
        {
            gold = 1200,
            stoneTier1 = 5,
            stoneTier2 = 2,
            unlockAccessoryId = "jade_pendant"
        }, "TestGrant", ChestTier.Rare);
        Assert.IsTrue(PlayerInventoryService.TryEquipAccessory("jade_pendant", out _));
        Assert.IsTrue(PlayerSkillService.TryLearnSkill("five_inch_punch", out _));

        Vector3 savedPos = new Vector3(4.5f, player.transform.position.y, -12.25f);
        var cc = player.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        player.transform.position = savedPos;
        if (cc != null) cc.enabled = true;

        Assert.IsTrue(ZenithSaveService.SaveCurrentProgress(capturePlayerTransform: true), "Manual save must succeed.");
        Assert.IsTrue(ZenithSaveService.HasSaveFile, "Save file must exist on disk.");

        // Wipe in-memory state cleanly
        ZenithSaveService.StartNewCampaign();
        Assert.IsFalse(ZenithProgressionState.HasSpokenToMasterStory);
        Assert.AreEqual(0, PlayerInventoryService.OwnedAccessoryCount);
        Assert.AreEqual(0, PlayerSkillService.LearnedCount);

        // Load from disk
        Assert.IsTrue(ZenithSaveService.LoadSavedProgress(out string loadedScene));
        Assert.AreEqual("Stage1_MountainForest", loadedScene);
        Assert.IsTrue(ZenithProgressionState.HasSpokenToMasterStory);
        Assert.AreEqual(ZenithProgressionState.QuestSideMastery, ZenithProgressionState.TrackedQuestId);
        Assert.IsTrue(ZenithProgressionState.HasKeyItem(ZenithProgressionState.KeyItemZenithScroll));
        Assert.IsTrue(PlayerInventoryService.FindAccessory("jade_pendant").isEquipped);
        Assert.IsTrue(PlayerSkillService.IsLearned("five_inch_punch"));
        Assert.GreaterOrEqual(PlayerInventoryService.StoneTier2, 2);

        // Load scene and verify pending spawn teleport
        yield return Load("Stage1_MountainForest");
        var reloadedPlayer = Object.FindAnyObjectByType<PlayerController>();
        Assert.Less(Vector3.Distance(
            new Vector3(reloadedPlayer.transform.position.x, 0f, reloadedPlayer.transform.position.z),
            new Vector3(savedPos.x, 0f, savedPos.z)), 0.75f, "Loaded player must spawn near saved position.");
        yield return null;
        var checkpoint = ZenithSaveService.PeekSaveSummary();
        Assert.IsTrue(checkpoint.hasPlayerPosition, "Continue must preserve the checkpoint for the next Continue.");
        Assert.AreEqual(savedPos.x, checkpoint.posX, 0.75f);
        Assert.AreEqual(savedPos.z, checkpoint.posZ, 0.75f);
    }

    [UnityTest]
    public IEnumerator MainMenu_ShowsContinueWhenSaveExists_AndPauseSaveWritesFile()
    {
        yield return Load("Stage1_MountainForest");
        ZenithProgressionState.MarkSpokenToMasterStory();
        var pause = PauseMenuController.Instance;
        Assert.IsNotNull(pause);
        Assert.IsNotNull(pause.saveButton, "PauseMenuController must expose a Save Game button.");

        pause.Pause();
        yield return new WaitForSecondsRealtime(0.15f);
        ZenithSaveService.DeleteSaveForTests();
        Assert.IsFalse(ZenithSaveService.HasSaveFile);

        pause.saveButton.onClick.Invoke();
        yield return null;
        Assert.IsTrue(ZenithSaveService.HasSaveFile, "Clicking Save Game in Pause Menu must write save file.");
        pause.Resume();

        yield return Load("MainMenu");
        var menu = Object.FindAnyObjectByType<MainMenuController>();
        Assert.IsNotNull(menu);
        Assert.IsNotNull(menu.continueButton, "MainMenu must render a Continue button when a save file exists.");
        Assert.AreEqual("TIẾP TỤC", menu.continueButton.GetComponentInChildren<TMP_Text>(true).text);
        Assert.AreEqual("TRÒ CHƠI MỚI", menu.play.GetComponentInChildren<TMP_Text>(true).text);
        yield return CaptureIfRequested("05_MainMenu_Continue");
    }
}
