using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public class IntroCutsceneAndTrailerPlayModeTests
{
    private string priorLang;

    [SetUp]
    public void SaveSettingsState()
    {
        GameSettingsService.Initialize();
        priorLang = GameSettingsService.Data != null ? GameSettingsService.Data.languageCode : "vi";
    }

    [TearDown]
    public void RestoreSettingsState()
    {
        TrailerCinemaDirector.EnableDirectorMode(false);
        if (TrailerCinemaDirector.Instance != null)
            TrailerCinemaDirector.Instance.ResetAll();
        if (IntroCutscenePlayer.ActiveInstance != null)
            UnityEngine.Object.DestroyImmediate(IntroCutscenePlayer.ActiveInstance.gameObject);
        Time.timeScale = 1f;
        Time.fixedDeltaTime = 0.02f;
        if (GameSettingsService.Data != null)
        {
            GameSettingsService.Data.languageCode = priorLang;
            GameSettingsService.Apply();
        }
    }

    [UnityTest]
    public IEnumerator IntroPanelsLoadAsSixSprites()
    {
        yield return null;
        string[] paths =
        {
            "UI/Intro/Intro_Panel_01_Valley",
            "UI/Intro/Intro_Panel_02_Cataclysm",
            "UI/Intro/Intro_Panel_03_Sunburn",
            "UI/Intro/Intro_Panel_04_Master",
            "UI/Intro/Intro_Panel_05_Vow",
            "UI/Intro/Intro_Panel_06_Clash",
            "UI/Intro/Interlude_01_Seal",
            "UI/Intro/Interlude_02_Horizon",
            "UI/Intro/Interlude_03_Threshold",
        };
        for (int i = 0; i < paths.Length; i++)
        {
            Sprite sp = Resources.Load<Sprite>(paths[i]);
            Assert.IsNotNull(sp, $"Expected comic panel sprite at Resources/{paths[i]}.");
            Assert.GreaterOrEqual(sp.rect.width, 1920f, $"Expected 1920px width for {paths[i]}.");
            Assert.GreaterOrEqual(sp.rect.height, 1080f, $"Expected 1080px height for {paths[i]}.");
        }
    }

    [UnityTest]
    public IEnumerator IntroCutsceneAdvancesLocalizesAndSkipsCleanly()
    {
        yield return SceneManager.LoadSceneAsync("MainMenu");
        yield return null;
        var menu = UnityEngine.Object.FindAnyObjectByType<MainMenuController>();
        Assert.IsNotNull(menu, "MainMenuController missing in MainMenu.");
        Assert.IsNotNull(Camera.main, "Camera.main missing in MainMenu.");

        GameSettingsService.Data.languageCode = "vi";
        GameSettingsService.Apply();

        bool capture = Environment.GetCommandLineArgs().Contains("-introTrailerCaptures");
        string folder = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "UI-Polish", "IntroTrailer");
        if (capture) Directory.CreateDirectory(folder);

        bool finished = false;
        IEnumerator RunCutscene()
        {
            yield return IntroCutscenePlayer.PlayBlocking(menu);
            finished = true;
        }
        menu.StartCoroutine(RunCutscene());

        float wait = 3f;
        while (!IntroCutscenePlayer.IsPlaying && wait > 0f)
        {
            wait -= Time.unscaledDeltaTime;
            yield return null;
        }
        Assert.IsTrue(IntroCutscenePlayer.IsPlaying, "IntroCutscenePlayer did not enter playing state.");
        var player = IntroCutscenePlayer.ActiveInstance;
        Assert.IsNotNull(player);

        // Wait for fade-in cleanly
        yield return new WaitForSecondsRealtime(0.40f);
        Assert.AreEqual(0, player.CurrentPanelIndex);
        StringAssert.Contains("Thung Lũng Rừng Núi", player.CurrentCaptionText);
        if (capture) CaptureCanvas(player.GetRootCanvas(), Camera.main, folder, "Intro_Panel01_vi");

        // Advance to Panel 1, 2, 3 (Master & Relics)
        for (int step = 1; step <= 3; step++)
        {
            player.AdvancePanelForTest();
            yield return new WaitForSecondsRealtime(0.46f);
            Assert.AreEqual(step, player.CurrentPanelIndex);
        }
        StringAssert.Contains("Sư Phụ", player.CurrentCaptionText);
        if (capture) CaptureCanvas(player.GetRootCanvas(), Camera.main, folder, "Intro_Panel04_vi");

        // Advance to Panel 4 (Hero Vow) and test live EN switch
        player.AdvancePanelForTest();
        GameSettingsService.Data.languageCode = "en";
        GameSettingsService.Apply();
        yield return new WaitForSecondsRealtime(0.46f);
        Assert.AreEqual(4, player.CurrentPanelIndex);
        StringAssert.Contains("deflect", player.CurrentCaptionText);
        if (capture) CaptureCanvas(player.GetRootCanvas(), Camera.main, folder, "Intro_Panel05_en");

        // Advance to Panel 5 -> Finale Title Beat
        player.AdvancePanelForTest();
        yield return new WaitForSecondsRealtime(0.25f);
        Assert.AreEqual(5, player.CurrentPanelIndex);
        player.AdvancePanelForTest();
        yield return new WaitForSecondsRealtime(0.75f);
        Assert.IsTrue(player.IsTitleBeatActive, "Expected Finale ZENITH title beat after Panel 6.");
        if (capture) CaptureCanvas(player.GetRootCanvas(), Camera.main, folder, "Intro_TitleCard_en");

        // Complete cleanly
        player.AdvancePanelForTest();
        yield return new WaitForSecondsRealtime(0.45f);
        Assert.IsTrue(finished, "IntroCutscenePlayer.PlayBlocking should complete cleanly after finale.");
        Assert.IsFalse(IntroCutscenePlayer.IsPlaying);

        // Verify instant Skip path
        finished = false;
        menu.StartCoroutine(RunCutscene());
        yield return new WaitForSecondsRealtime(0.25f);
        Assert.IsTrue(IntroCutscenePlayer.IsPlaying);
        IntroCutscenePlayer.ActiveInstance.SkipForTest();
        yield return new WaitForSecondsRealtime(0.50f);
        Assert.IsTrue(finished, "SkipForTest must exit cutscene promptly.");
        Assert.IsFalse(IntroCutscenePlayer.IsPlaying);
    }

    [UnityTest]
    public IEnumerator TrailerCinemaDirectorControlsHudSlowMoCameraAndOutro()
    {
        yield return SceneManager.LoadSceneAsync("Stage1_MountainForest");
        float timeout = 15f;
        while ((TrailerCinemaDirector.Instance == null
                || ZenithGameplayHUD.Instance == null
                || Camera.main == null)
               && timeout > 0f)
        {
            timeout -= Time.unscaledDeltaTime;
            yield return null;
        }

        var director = TrailerCinemaDirector.Instance;
        var hud = ZenithGameplayHUD.Instance;
        var camFollow = UnityEngine.Object.FindAnyObjectByType<ThirdPersonCamera>();
        var playerCtrl = UnityEngine.Object.FindAnyObjectByType<PlayerController>();
        var playerInput = playerCtrl != null ? playerCtrl.GetComponent<PlayerInput>() : null;
        Assert.IsNotNull(director, "TrailerCinemaDirector auto-spawn missing in Stage1_MountainForest.");
        Assert.IsNotNull(hud, "ZenithGameplayHUD missing in Stage1_MountainForest.");
        Assert.IsNotNull(Camera.main, "Camera.main missing in Stage1_MountainForest.");
        Assert.IsNotNull(playerCtrl, "PlayerController missing in Stage1_MountainForest.");
        Assert.IsFalse(TrailerCinemaDirector.IsDirectorModeEnabled, "Director Mode must default to OFF.");

        TrailerCinemaDirector.EnableDirectorMode(true);
        Assert.IsTrue(TrailerCinemaDirector.IsDirectorModeEnabled);

        bool capture = Environment.GetCommandLineArgs().Contains("-introTrailerCaptures");
        string folder = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "UI-Polish", "IntroTrailer");
        if (capture) Directory.CreateDirectory(folder);

        // 1. Clean Cinema Mode hides HUD cleanly
        director.SetHudHidden(true);
        yield return new WaitForSecondsRealtime(0.25f);
        Assert.IsTrue(TrailerCinemaDirector.IsHudHidden);
        var hudGroup = hud.GetComponentInChildren<Canvas>(true).GetComponent<CanvasGroup>();
        Assert.Less(hudGroup.alpha, 0.05f, "GameplayHUD must fade out when Cinema HUD Hide is active.");

        // 2. Slow-motion scaling
        director.SetSlowMotion(0.35f);
        Assert.AreEqual(0.35f, Time.timeScale, 0.001f);
        Assert.AreEqual(0.35f, director.CurrentSlowMoScale, 0.001f);

        // 3. Free-cam + Orbit camera override (and verify exiting Free-Cam leaves player input active)
        director.ToggleFreeCam();
        yield return null;
        Assert.IsTrue(director.IsFreeCamActive);
        Assert.IsTrue(playerCtrl.IsCinematicLocked, "Free-Cam should lock PlayerController via SetCinematicLock.");
        if (playerInput != null)
            Assert.IsTrue(playerInput.enabled, "Free-Cam must NOT disable PlayerInput component.");

        director.ToggleFreeCam();
        yield return null;
        Assert.IsFalse(director.IsFreeCamActive);
        Assert.IsFalse(playerCtrl.IsCinematicLocked, "Exiting Free-Cam must restore PlayerController input lock.");
        if (playerInput != null)
            Assert.IsTrue(playerInput.enabled, "Exiting Free-Cam must keep PlayerInput.enabled == true.");

        director.ToggleFreeCam();
        director.ToggleOrbit();
        yield return null;
        yield return null;
        Assert.IsTrue(director.IsFreeCamActive);
        Assert.IsTrue(director.IsOrbitActive);
        if (camFollow != null)
            Assert.IsTrue(camFollow.CinematicOverrideActive, "ThirdPersonCamera must enter CinematicOverrideActive during Free-Cam/Orbit.");

        if (capture) CaptureCanvas(hud.GetComponentInChildren<Canvas>(true), Camera.main, folder, "Trailer_Stage1_CinemaClean");

        // 4. ZENITH Trailer Outro Title Card (F11)
        GameSettingsService.Data.languageCode = "vi";
        GameSettingsService.Apply();
        director.ToggleTitleCard(true);
        yield return new WaitForSecondsRealtime(0.75f);
        Assert.IsTrue(director.IsTitleCardVisible);
        if (capture) CaptureCanvas(director.GetOverlayCanvas(), Camera.main, folder, "Trailer_Outro_TitleCard_vi");

        // 5. Full Reset restores normal gameplay state
        director.ResetAll();
        yield return new WaitForSecondsRealtime(0.25f);
        Assert.IsFalse(TrailerCinemaDirector.IsHudHidden);
        Assert.IsFalse(director.IsFreeCamActive);
        Assert.IsFalse(director.IsOrbitActive);
        Assert.IsFalse(director.IsTitleCardVisible);
        Assert.AreEqual(1.0f, Time.timeScale, 0.001f);
        if (camFollow != null)
            Assert.IsFalse(camFollow.CinematicOverrideActive);
    }

    private static void CaptureCanvas(Canvas canvas, Camera camera, string folder, string name)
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
            canvas.planeDistance = Mathf.Max(0.25f, camera.nearClipPlane + 0.05f);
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
            UnityEngine.Object.Destroy(pixels);
        }
    }
}
