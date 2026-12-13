using System;
using System.Collections;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public sealed class RealtimeCutscenePlayModeTests
{
    private bool priorSkipAutoPlay;
    private string priorLanguage;

    [SetUp]
    public void SetUp()
    {
        GameSettingsService.Initialize();
        priorLanguage = GameSettingsService.Data != null ? GameSettingsService.Data.languageCode : "vi";
        priorSkipAutoPlay = IntroCutscenePlayer.SkipAutoPlayForTests;
        Time.timeScale = 1f;
    }

    [TearDown]
    public void TearDown()
    {
        if (ZenithRealtimeCutsceneDirector.ActiveInstance != null)
        {
            ZenithRealtimeCutsceneDirector.ActiveInstance.SkipForTest();
            Object.DestroyImmediate(ZenithRealtimeCutsceneDirector.ActiveInstance.gameObject);
        }
        if (IntroCutscenePlayer.ActiveInstance != null)
        {
            Object.DestroyImmediate(IntroCutscenePlayer.ActiveInstance.gameObject);
        }

        Time.timeScale = 1f;
        IntroCutscenePlayer.SkipAutoPlayForTests = priorSkipAutoPlay;
        if (GameSettingsService.Data != null && !string.IsNullOrEmpty(priorLanguage))
        {
            GameSettingsService.Data.languageCode = priorLanguage;
            GameSettingsService.Apply();
        }
    }

    [UnityTest]
    public IEnumerator OpeningIntro_FromMainMenu_ActivatesCinematicOverride_ShowsZenithTitle_AndRestoresOnSkip()
    {
        GameSettingsService.Data.languageCode = "en";
        GameSettingsService.Apply();
        IntroCutscenePlayer.SkipAutoPlayForTests = false;

        yield return SceneManager.LoadSceneAsync("MainMenu");
        yield return null;

        var menu = Object.FindAnyObjectByType<MainMenuController>();
        Assert.IsNotNull(menu, "MainMenuController missing in MainMenu.");
        ZenithSaveService.StartNewCampaign();
        menu.play.onClick.Invoke();

        yield return WaitUntil(
            () => SceneManager.GetActiveScene().name == "Stage1_MountainForest" && ZenithRealtimeCutsceneDirector.IsPlaying,
            90f,
            "New Game must load Stage1_MountainForest and start ZenithRealtimeCutsceneDirector.");

        var director = ZenithRealtimeCutsceneDirector.ActiveInstance;
        Assert.IsNotNull(director);
        Assert.IsTrue(IntroCutscenePlayer.IsPlaying, "IntroCutscenePlayer.IsPlaying must mirror ZenithRealtimeCutsceneDirector.IsPlaying.");

        yield return new WaitForSecondsRealtime(0.35f);

        var cam = Object.FindAnyObjectByType<ThirdPersonCamera>();
        Assert.IsNotNull(cam, "ThirdPersonCamera missing in Stage1_MountainForest.");
        Assert.IsTrue(cam.CinematicOverrideActive, "ThirdPersonCamera.CinematicOverrideActive must be true during 3D Opening Intro.");

        if (ZenithQuestTrackerUI.Instance != null)
        {
            Assert.IsFalse(ZenithQuestTrackerUI.Instance.IsHudVisible, "Quest tracker HUD must hide during 3D Opening Intro.");
        }

        // Beat 0: High unobstructed aerial flythrough & opening caption (spoiler-free)
        Assert.AreEqual(0, director.CurrentBeatIndex);
        AssertNoForbiddenSpoilers(ZenithRealtimeCutsceneDirector.CurrentOverlayText, "Beat 0");

        // Jump to mid Beat 0 (aerial flythrough) — camera must remain high & unobstructed, no skill showcase
        director.JumpToTimeForTest(4.2f);
        yield return new WaitForSecondsRealtime(0.25f);
        Assert.AreEqual(0, director.CurrentBeatIndex);
        Assert.IsTrue(cam.CinematicOverrideActive);

        // Jump to Beat 1 (Open Sky ZENITH Title Drop)
        director.JumpToTimeForTest(9.2f);
        yield return new WaitForSecondsRealtime(0.30f);
        Assert.AreEqual(1, director.CurrentBeatIndex);
        Assert.IsTrue(director.IsTitleBeatActive, "Beat 1 must activate open-sky ZENITH title drop.");
        StringAssert.Contains("ZENITH", ZenithRealtimeCutsceneDirector.CurrentOverlayText);
        AssertNoForbiddenSpoilers(ZenithRealtimeCutsceneDirector.CurrentOverlayText, "Beat 1 Sky Title");

        Canvas canvas = director.GetRootCanvas();
        Assert.IsNotNull(canvas);
        foreach (TMP_Text tmp in canvas.GetComponentsInChildren<TMP_Text>(false))
        {
            if (tmp != null && tmp.gameObject.activeInHierarchy && !string.IsNullOrWhiteSpace(tmp.text))
            {
                AssertNoForbiddenSpoilers(tmp.text, $"Beat 1 TMP '{tmp.name}'");
            }
        }

        // Jump to Beat 2 (Smooth sky-to-player descent into ThirdPersonCamera)
        director.JumpToTimeForTest(13.2f);
        yield return new WaitForSecondsRealtime(0.25f);
        Assert.AreEqual(2, director.CurrentBeatIndex);
        Assert.IsFalse(director.IsTitleBeatActive, "Beat 2 descent must clear the ZENITH title.");
        Assert.IsTrue(cam.CinematicOverrideActive);

        // Instant skip & full state restoration
        director.SkipForTest();
        yield return WaitUntil(() => !ZenithRealtimeCutsceneDirector.IsPlaying && !IntroCutscenePlayer.IsPlaying, 5f,
            "SkipForTest did not terminate 3D Opening Intro.");

        Assert.IsFalse(cam.CinematicOverrideActive, "CinematicOverrideActive must be released after skip.");
        Assert.AreEqual(1f, Time.timeScale, 0.01f, "Time.timeScale must be 1 after skip.");
        Assert.IsEmpty(ZenithRealtimeCutsceneDirector.CurrentOverlayText, "CurrentOverlayText must clear on cleanup.");

        var player = Object.FindAnyObjectByType<PlayerController>();
        Assert.IsNotNull(player);
        Assert.IsTrue(player.enabled, "PlayerController must be enabled after skip.");
        Assert.IsFalse(player.IsCinematicLocked, "PlayerController must not stay cinematically locked.");
        var pInput = player.GetComponent<PlayerInput>();
        if (pInput != null)
        {
            Assert.IsTrue(pInput.inputIsActive, "PlayerInput must be re-activated after skip.");
        }

        var enemies = Object.FindObjectsByType<DesertEnemyController>(FindObjectsInactive.Exclude);
        Assert.Greater(enemies.Length, 0, "Expected Stage 1 enemies in scene.");
        for (int i = 0; i < enemies.Length; i++)
        {
            Assert.IsTrue(enemies[i].enabled, $"Enemy '{enemies[i].name}' must be re-enabled after intro skip.");
            Assert.AreEqual("Enemy", enemies[i].gameObject.tag, $"Enemy '{enemies[i].name}' tag must be restored to Enemy.");
        }
    }

    [UnityTest]
    public IEnumerator OpeningIntro_SkipsImmediately_WhenSkipAutoPlayForTestsIsTrue()
    {
        IntroCutscenePlayer.SkipAutoPlayForTests = true;
        ZenithRealtimeCutsceneDirector.QueueOpeningIntro();

        yield return SceneManager.LoadSceneAsync("Stage1_MountainForest");
        yield return null;
        yield return null;

        Assert.IsFalse(ZenithRealtimeCutsceneDirector.IsPlaying, "3D Opening Intro must skip when SkipAutoPlayForTests is true.");
        Assert.IsFalse(IntroCutscenePlayer.IsPlaying);

        var cam = Object.FindAnyObjectByType<ThirdPersonCamera>();
        if (cam != null)
        {
            Assert.IsFalse(cam.CinematicOverrideActive);
        }
    }

    [UnityTest]
    public IEnumerator PostBossEpilogue_PlaysSpoilerFreeToBeContinued_AndCleansUpOnSkip()
    {
        string[] langs = { "en", "vi" };
        string[] expectedSubs = { "TO BE CONTINUED", "CÒN TIẾP" };

        for (int i = 0; i < langs.Length; i++)
        {
            GameSettingsService.Data.languageCode = langs[i];
            GameSettingsService.Apply();

            yield return SceneManager.LoadSceneAsync("LavaBossArena");
            yield return null;

            Object.FindAnyObjectByType<BossCinematicDirector>()?.BypassForCombatTests();
            var boss = Object.FindAnyObjectByType<LavaBossController>();
            var overlay = Object.FindAnyObjectByType<BossOutcomeOverlay>(FindObjectsInactive.Include);
            Assert.IsNotNull(boss);
            Assert.IsNotNull(overlay);

            yield return WaitUntil(() => boss.CanReceiveCombatHit, 5f, "Boss not ready for hit.");
            boss.TakeCombatHit(Vector3.forward, 0f, 9999f, 0f, true, false);
            yield return WaitUntil(() => overlay.Visible && overlay.panel != null && overlay.panel.alpha >= 0.9f, 5f,
                "Victory overlay did not appear.");

            IntroCutscenePlayer.SkipAutoPlayForTests = false;
            overlay.continueJourney.onClick.Invoke();

            yield return WaitUntil(() => ZenithRealtimeCutsceneDirector.IsPlaying, 5f,
                $"Post-Boss 3D Epilogue did not start for '{langs[i]}'.");

            var director = ZenithRealtimeCutsceneDirector.ActiveInstance;
            Assert.IsNotNull(director);
            Assert.IsTrue(IntroCutscenePlayer.IsPlaying);

            var cam = Object.FindAnyObjectByType<ThirdPersonCamera>();
            yield return new WaitForSecondsRealtime(0.25f);
            if (cam != null)
            {
                Assert.IsTrue(cam.CinematicOverrideActive, "ThirdPersonCamera.CinematicOverrideActive must be true during Epilogue.");
            }

            // Verify Beat 1 upward Zenith sun tilt
            director.JumpToTimeForTest(5.4f);
            yield return new WaitForSecondsRealtime(0.20f);
            Assert.AreEqual(1, director.CurrentBeatIndex);
            AssertNoForbiddenSpoilers(ZenithRealtimeCutsceneDirector.CurrentOverlayText, $"Epilogue Beat 1 ({langs[i]})");

            // Verify Beat 2 ZENITH + To Be Continued / Còn tiếp
            director.JumpToTimeForTest(9.6f);
            yield return new WaitForSecondsRealtime(0.25f);
            Assert.AreEqual(2, director.CurrentBeatIndex);
            Assert.IsTrue(director.IsTitleBeatActive);

            string overlayText = ZenithRealtimeCutsceneDirector.CurrentOverlayText;
            StringAssert.Contains("ZENITH", overlayText);
            Assert.IsTrue(
                overlayText.IndexOf(expectedSubs[i], StringComparison.OrdinalIgnoreCase) >= 0,
                $"Expected '{expectedSubs[i]}' in Epilogue text ({langs[i]}), got '{overlayText}'.");
            AssertNoForbiddenSpoilers(overlayText, $"Epilogue Beat 2 ({langs[i]})");

            // Skip & verify clean MainMenu transition + cleanup
            director.SkipForTest();
            yield return WaitUntil(() => SceneManager.GetActiveScene().name == "MainMenu", 8f,
                "Epilogue skip did not transition cleanly to MainMenu.");

            Assert.IsFalse(ZenithRealtimeCutsceneDirector.IsPlaying);
            Assert.IsFalse(IntroCutscenePlayer.IsPlaying);
            Assert.AreEqual(1f, Time.timeScale, 0.01f);
            Assert.IsEmpty(ZenithRealtimeCutsceneDirector.CurrentOverlayText);
        }
    }

    private static void AssertNoForbiddenSpoilers(string text, string context)
    {
        if (string.IsNullOrEmpty(text)) return;
        Assert.IsFalse(
            Regex.IsMatch(text, @"\b(?:Stage\s*[12]|Màn\s*[12]|Part\s*2|Phần\s*2|Sequel|Secret\s*Boss|Final\s*Boss|Nham\s*Ma)\b",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
            $"Cutscene leaked forbidden stage/spoiler text in {context}: '{text}'.");
    }

    private static IEnumerator WaitUntil(Func<bool> predicate, float timeoutSeconds, string failMessage)
    {
        float deadline = Time.realtimeSinceStartup + timeoutSeconds;
        while (!predicate() && Time.realtimeSinceStartup < deadline)
        {
            yield return null;
        }
        Assert.IsTrue(predicate(), failMessage);
    }
}
