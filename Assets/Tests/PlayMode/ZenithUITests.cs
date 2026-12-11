using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class ZenithUITests
{
    byte[] settingsBefore;
    string runtimeBefore;

    [SetUp]
    public void RememberSettings()
    {
        IntroCutscenePlayer.SkipAutoPlayForTests = true;
#if UNITY_EDITOR
        GameSettingsService.EditorTestSavePath = Path.Combine(Application.temporaryCachePath, System.Guid.NewGuid() + ".json");
#endif
        settingsBefore = File.Exists(GameSettingsService.SavePath) ? File.ReadAllBytes(GameSettingsService.SavePath) : null;
        runtimeBefore = JsonUtility.ToJson(GameSettingsService.Data);
        GameSettingsService.Initialize();
    }

    [TearDown]
    public void RestoreSettings()
    {
        IntroCutscenePlayer.SkipAutoPlayForTests = false;
        KeybindRebindService.Cancel();
        if (PauseMenuController.IsPaused) PauseMenuController.Instance.Resume();
        if (settingsBefore != null) File.WriteAllBytes(GameSettingsService.SavePath, settingsBefore);
        else if (File.Exists(GameSettingsService.SavePath)) File.Delete(GameSettingsService.SavePath);
        JsonUtility.FromJsonOverwrite(runtimeBefore, GameSettingsService.Data);
        GameSettingsService.Apply();
        KeybindRebindService.Restore();
#if UNITY_EDITOR
        GameSettingsService.EditorTestSavePath = null;
#endif
    }

    [Test]
    public void SettingsRoundTripClampsSensitivityAndRestoresLanguage()
    {
        GameSettingsService.Data.mouseSensitivityX = 12;
        GameSettingsService.Data.languageCode = "en";
        GameSettingsService.Save();
        GameSettingsService.Initialize();
        Assert.AreEqual(4,GameSettingsService.Data.mouseSensitivityX);
        Assert.AreEqual("SETTINGS",LocalizationService.Get("settings"));
    }

    [Test]
    public void CompositePartsRebindPersistAndCancel()
    {
        var binding = KeybindRebindService.Bindings().First(b => b.action.name == "Move" && b.action.bindings[b.index].name == "up");
        var action = binding.action;
        action.ApplyBindingOverride(binding.index,"<Keyboard>/i");
        GameSettingsService.Data.inputRebindsJson = KeybindRebindService.Actions.SaveBindingOverridesAsJson();
        GameSettingsService.Save();
        action.RemoveBindingOverride(binding.index);
        GameSettingsService.Initialize();
        Assert.AreEqual("<Keyboard>/i",action.bindings[binding.index].effectivePath);
        bool cancelled = false;
        KeybindRebindService.Begin(action,binding.index,ok => cancelled = !ok);
        KeybindRebindService.Cancel();
        Assert.IsTrue(cancelled);
        Assert.AreEqual("<Keyboard>/i",action.bindings[binding.index].effectivePath);
        KeybindRebindService.Reset();
        Assert.AreEqual(action.bindings[binding.index].path,action.bindings[binding.index].effectivePath);
    }

    static IEnumerator Capture(string name)
    {
        if (!System.Array.Exists(System.Environment.GetCommandLineArgs(), a => a == "-zenithUICaptures")) yield break;
        string folder = Path.GetFullPath("Logs/UI-Captures");
        Directory.CreateDirectory(folder);
        yield return new WaitForSecondsRealtime(.28f);
        var camera = Camera.main;
        var canvas = Object.FindObjectsByType<Canvas>().First(c => c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay);
        var target = RenderTexture.GetTemporary(1280,720,24);
        var previous = RenderTexture.active;
        var pixels = new Texture2D(1280,720,TextureFormat.RGB24,false);
        try
        {
            camera.targetTexture = target;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = camera.nearClipPlane + .1f;
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0,0,1280,720),0,0);
            pixels.Apply();
            File.WriteAllBytes(Path.Combine(folder,name+".png"),pixels.EncodeToPNG());
        }
        finally
        {
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            camera.targetTexture = null;
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            Object.Destroy(pixels);
        }
    }

    [UnityTest]
    public IEnumerator InteractiveRebindAcceptsKeyboardAndEscapeKeepsBinding()
    {
        var keyboard = InputSystem.AddDevice<Keyboard>();
        try
        {
            var b = KeybindRebindService.Bindings().First(row => row.action.name == "Sprint");
            bool? accepted = null;
            KeybindRebindService.Begin(b.action,b.index,ok => accepted = ok);
            InputSystem.QueueStateEvent(keyboard,new UnityEngine.InputSystem.LowLevel.KeyboardState(Key.I));
            yield return new WaitForSecondsRealtime(.3f);
            Assert.AreEqual(true,accepted);
            Assert.AreEqual("<Keyboard>/i",b.action.bindings[b.index].effectivePath);
            InputSystem.QueueStateEvent(keyboard,new UnityEngine.InputSystem.LowLevel.KeyboardState());
            yield return null;
            accepted = null;
            KeybindRebindService.Begin(b.action,b.index,ok => accepted = ok);
            InputSystem.QueueStateEvent(keyboard,new UnityEngine.InputSystem.LowLevel.KeyboardState(Key.Escape));
            yield return new WaitForSecondsRealtime(.3f);
            Assert.AreEqual(false,accepted);
            Assert.AreEqual("<Keyboard>/i",b.action.bindings[b.index].effectivePath);

            // Verify new combat actions expose localized names and accept rebinding cleanly
            string[] expectedActions = { "Sprint", "SprintToggle", "Dodge", "ParryGuard", "Attack", "LockOn", "Interact", "Inventory", "Skill1", "Skill8", "Item1", "Item4" };
            foreach (string actionName in expectedActions)
            {
                Assert.IsTrue(KeybindRebindService.Bindings().Any(row => row.action.name == actionName),
                    $"Controls keybind list missing '{actionName}'.");
                Assert.AreNotEqual(actionName, LocalizationService.Get(actionName),
                    $"LocalizationService missing localized label for '{actionName}'.");
            }
        }
        finally
        {
            KeybindRebindService.Cancel();
            InputSystem.RemoveDevice(keyboard);
        }
    }

    [UnityTest]
    public IEnumerator MenuSettingsAndPlayReachPausableGameplay()
    {
        yield return SceneManager.LoadSceneAsync("MainMenu");
        yield return null;
        var menu = Object.FindAnyObjectByType<MainMenuController>();
        Assert.IsNotNull(menu);
        Assert.AreEqual("BẮT ĐẦU", menu.play.GetComponentInChildren<TMPro.TextMeshProUGUI>().text);
        yield return Capture("MainMenu");
        menu.options.onClick.Invoke();
        yield return new WaitForSecondsRealtime(.3f);
        Assert.IsTrue(menu.settings.gameObject.activeInHierarchy);
        GameSettingsService.Data.languageCode = "en";
        GameSettingsService.Apply();
        Assert.AreEqual("BACK",menu.settings.back.GetComponentInChildren<TMPro.TextMeshProUGUI>().text);
        yield return Capture("Settings");
        menu.settings.ShowTab(1);
        Assert.AreEqual(KeybindRebindService.Bindings().Count(),menu.settings.content.GetComponentsInChildren<ZenithKeybindRow>().Length);
        menu.settings.Close();
        yield return new WaitForSecondsRealtime(.3f);
        menu.play.onClick.Invoke();
        for (float deadline = Time.realtimeSinceStartup + 15; SceneManager.GetActiveScene().name != "ZenithUnity" && Time.realtimeSinceStartup < deadline;)
            yield return null;
        Assert.AreEqual("ZenithUnity",SceneManager.GetActiveScene().name);
        yield return null;
        var pause = PauseMenuController.Instance;
        Assert.IsNotNull(pause, "Gameplay scene has no active PauseMenu controller.");
        Assert.IsTrue(pause.isActiveAndEnabled);
        var keyboard = InputSystem.AddDevice<Keyboard>();
#if UNITY_EDITOR
        var editorRouting = InputSystem.settings.editorInputBehaviorInPlayMode;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
        try
        {
            InputSystem.QueueStateEvent(keyboard,new UnityEngine.InputSystem.LowLevel.KeyboardState(Key.Escape));
            InputSystem.Update();
            Assert.IsTrue(keyboard.escapeKey.isPressed, "Game input did not receive the synthetic Escape press.");
            keyboard.MakeCurrent();
            float deadline = Time.realtimeSinceStartup + 2;
            while (!PauseMenuController.IsPaused && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(PauseMenuController.IsPaused, $"current={Keyboard.current?.deviceId}, test={keyboard.deviceId}, key={keyboard.escapeKey.isPressed}, listening={KeybindRebindService.Listening}, end={KeybindRebindService.EndFrame}, frame={Time.frameCount}, controller={pause.isActiveAndEnabled}");
        }
        finally
        {
            InputSystem.RemoveDevice(keyboard);
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = editorRouting;
#endif
        }
        Assert.IsTrue(PauseMenuController.IsPaused);
        Assert.AreEqual(0,Time.timeScale);
        yield return Capture("Pause");
        pause.settingsButton.onClick.Invoke();
        yield return new WaitForSecondsRealtime(.3f);
        Assert.IsTrue(pause.settings.GetComponent<CanvasGroup>().interactable);
        pause.settings.Close();
        yield return new WaitForSecondsRealtime(.3f);
        pause.resumeButton.onClick.Invoke();
        Assert.IsFalse(PauseMenuController.IsPaused);
        Assert.AreEqual(1,Time.timeScale);
    }
}
