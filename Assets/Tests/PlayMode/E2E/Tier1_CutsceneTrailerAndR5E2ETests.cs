using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Zenith.E2E
{
    [TestFixture]
    public sealed class Tier1_CutsceneTrailerAndR5E2ETests : E2ETestBase
    {
        private const string TrueMcRigGuid = "4c7d8f7be67150246a219dc4e135d78b";
        private const string OldNewMcRigGuid = "ee5ffe8fadb503341ba04051003e0127";
        private const string LegacyMcRigGuid = "dc7d2430339b2154ebc0c0c6295e32c2";

        protected override bool SkipAutoIntro => false;

        // =====================================================================
        // Feature 11: Cutscene & KeyArt Parity with TrueMCRigged.fbx
        // =====================================================================

        [UnityTest]
        public IEnumerator F11_AllFiveGameplayAndMenuScenes_ReferenceNewMCRiggedAndNeverLegacyRig()
        {
            string[] scenePaths =
            {
                "Assets/ZenithUnity.unity",
                "Assets/Scenes/Stage1_MountainForest.unity",
                "Assets/Scenes/Stage2_SunburnRidge.unity",
                "Assets/Scenes/Stage2_SunburnGym.unity",
                "Assets/Scenes/LavaBossArena.unity"
            };

            for (int i = 0; i < scenePaths.Length; i++)
            {
                string fullPath = Path.Combine(ProjectRootPath, scenePaths[i]);
                Assert.IsTrue(File.Exists(fullPath), $"Missing scene file: {fullPath}");

                string content = File.ReadAllText(fullPath);
                Assert.IsTrue(content.Contains(TrueMcRigGuid),
                    $"Scene '{scenePaths[i]}' must reference TrueMCRigged.fbx GUID ({TrueMcRigGuid}).");
                Assert.IsFalse(content.Contains(OldNewMcRigGuid),
                    $"Scene '{scenePaths[i]}' still references previous NewMC_Rigged.fbx GUID ({OldNewMcRigGuid}).");
                Assert.IsFalse(content.Contains(LegacyMcRigGuid),
                    $"Scene '{scenePaths[i]}' still references legacy MC-rigged.fbx GUID ({LegacyMcRigGuid}).");
            }

            string setupScript = Path.Combine(ProjectRootPath, "Assets", "Editor", "PlayerSifuRunSetup.cs");
            Assert.IsTrue(File.Exists(setupScript));
            string setupContent = File.ReadAllText(setupScript);
            StringAssert.Contains("TrueMCRigged.fbx", setupContent);
            Assert.IsFalse(setupContent.Contains("MC-rigged.fbx"),
                "PlayerSifuRunSetup.cs must not reference legacy MC-rigged.fbx.");

            yield return null;
        }

        [UnityTest]
        public IEnumerator F11_SkillIconStudioRenderer_ReferencesNewMCRiggedNotLegacyRig()
        {
            string scriptPath = Path.Combine(ProjectRootPath, "Assets", "Editor", "SkillIconStudioRenderer.cs");
            Assert.IsTrue(File.Exists(scriptPath), "Assets/Editor/SkillIconStudioRenderer.cs missing.");

            string source = File.ReadAllText(scriptPath);
            StringAssert.Contains("TrueMCRigged.fbx", source,
                "SkillIconStudioRenderer.cs must be updated to render icons from Assets/Characters/TrueMCRigged.fbx.");
            Assert.IsFalse(source.Contains("MC-rigged"),
                "SkillIconStudioRenderer.cs must not reference legacy MC-rigged.fbx.");

            yield return null;
        }

        [UnityTest]
        public IEnumerator F11_IntroAndInterludePanels_ExistLoadCleanlyAndPlayThroughIntroCutscenePlayer()
        {
            string[] expectedResources =
            {
                "UI/Intro/Intro_Panel_01_Valley",
                "UI/Intro/Intro_Panel_02_Cataclysm",
                "UI/Intro/Intro_Panel_03_Sunburn",
                "UI/Intro/Intro_Panel_04_Master",
                "UI/Intro/Intro_Panel_05_Vow",
                "UI/Intro/Intro_Panel_06_Clash",
                "UI/Intro/Interlude_01_Seal",
                "UI/Intro/Interlude_02_Horizon",
                "UI/Intro/Interlude_03_Threshold"
            };

            for (int i = 0; i < expectedResources.Length; i++)
            {
                Texture2D tex = Resources.Load<Texture2D>(expectedResources[i]);
                Sprite sp = Resources.Load<Sprite>(expectedResources[i]);
                Assert.IsNotNull(tex, $"Cutscene texture missing in Resources: '{expectedResources[i]}'.");
                Assert.IsNotNull(sp, $"Cutscene sprite missing in Resources: '{expectedResources[i]}'.");
                Assert.Greater(tex.width, 256, $"Cutscene texture '{expectedResources[i]}' has invalid width.");
                Assert.Greater(tex.height, 256, $"Cutscene texture '{expectedResources[i]}' has invalid height.");
            }

            yield return LoadSceneAndWaitAsync("MainMenu");
            bool completed = false;
            IntroCutscenePlayer.PlayStandalone(() => completed = true);
            yield return WaitRealtimeUntil(() => IntroCutscenePlayer.IsPlaying, 3f, "IntroCutscenePlayer did not start.");

            var seenIndices = new HashSet<int>();
            for (int step = 0; step < 8 && IntroCutscenePlayer.IsPlaying; step++)
            {
                seenIndices.Add(IntroCutscenePlayer.ActiveInstance.CurrentPanelIndex);
                IntroCutscenePlayer.ActiveInstance.AdvancePanelForTest();
                yield return new WaitForSecondsRealtime(0.15f);
            }

            if (IntroCutscenePlayer.IsPlaying)
            {
                IntroCutscenePlayer.ActiveInstance.SkipForTest();
            }

            yield return WaitRealtimeUntil(() => completed && !IntroCutscenePlayer.IsPlaying, 5f,
                "IntroCutscenePlayer did not finish after advancing all panels.");
            Assert.GreaterOrEqual(seenIndices.Count, 6,
                "IntroCutscenePlayer must step through all 6 intro beats before finale.");
        }

        [UnityTest]
        public IEnumerator F11_MainMenuKeyArtAndSkillIcons_ExistLoadCleanlyAndMatchNewRigAssets()
        {
            string keyArtFull = Path.Combine(ProjectRootPath, "Assets", "UI", "Art", "UI_MainMenu_KeyArt.png");
            Assert.IsTrue(File.Exists(keyArtFull), "Assets/UI/Art/UI_MainMenu_KeyArt.png missing.");
            Assert.Greater(new FileInfo(keyArtFull).Length, 10240L, "UI_MainMenu_KeyArt.png is unexpectedly small.");

            string[] skillIds =
            {
                "five_inch_punch",
                "crescent_kick",
                "charge_fist",
                "jumping_uppercut",
                "webster_side_kick",
                "super_blast"
            };

            for (int i = 0; i < skillIds.Length; i++)
            {
                string iconPath = Path.Combine(ProjectRootPath, "Assets", "UI", "Art", "SkillIcons", $"Icon_Skill_{skillIds[i]}.png");
                Assert.IsTrue(File.Exists(iconPath), $"Missing skill icon PNG: {iconPath}");
                Assert.Greater(new FileInfo(iconPath).Length, 1024L, $"Skill icon PNG is empty/corrupt: {iconPath}");

                SkillDefinitionSO def = PlayerSkillService.FindSkill(skillIds[i]);
                Assert.IsNotNull(def, $"SkillDefinitionSO '{skillIds[i]}' not loaded in Resources/Skills.");
                Assert.IsNotNull(def.icon, $"SkillDefinitionSO '{skillIds[i]}' has null icon Sprite.");
            }

#if UNITY_EDITOR
            Texture2D keyTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/UI/Art/UI_MainMenu_KeyArt.png");
            Assert.IsNotNull(keyTex, "AssetDatabase failed to load UI_MainMenu_KeyArt.png.");
            Assert.GreaterOrEqual(keyTex.width, 1024);
#endif

            yield return null;
        }

        [UnityTest]
        public IEnumerator F11_IntroCutsceneCanvas_UsesInkAndEmberStylingAndCleanViEnCaptions()
        {
            yield return LoadSceneAndWaitAsync("MainMenu");

            string[] langs = { "vi", "en" };
            foreach (string lang in langs)
            {
                SetLanguage(lang);
                bool completed = false;
                IntroCutscenePlayer.PlayStandalone(() => completed = true);
                yield return WaitRealtimeUntil(() => IntroCutscenePlayer.IsPlaying, 3f);

                Canvas canvas = IntroCutscenePlayer.ActiveInstance.GetRootCanvas();
                Assert.IsNotNull(canvas, "IntroCutscenePlayer.GetRootCanvas() returned null.");

                var images = canvas.GetComponentsInChildren<Image>(false);
                for (int i = 0; i < images.Length; i++)
                {
                    Image img = images[i];
                    if (img == null || !img.enabled) continue;
                    string n = img.gameObject.name;
                    if (n.IndexOf("Border", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        n.IndexOf("Frame", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        n.IndexOf("Divider", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        Assert.IsFalse(IsGoldOrOrangeColor(img.color),
                            $"IntroCutsceneCanvas ({lang}) '{n}' still uses gold/orange border color {img.color}.");
                    }
                }

                var texts = canvas.GetComponentsInChildren<TMP_Text>(false);
                for (int i = 0; i < texts.Length; i++)
                {
                    if (texts[i] != null && texts[i].gameObject.activeInHierarchy && !string.IsNullOrWhiteSpace(texts[i].text))
                    {
                        AssertTmpCleanAndNoFallback(texts[i], $"IntroCutscene ({lang}) -> {texts[i].name}");
                    }
                }

                IntroCutscenePlayer.ActiveInstance.SkipForTest();
                yield return WaitRealtimeUntil(() => completed && !IntroCutscenePlayer.IsPlaying, 5f);
            }
        }

        // =====================================================================
        // Feature 12: Spoiler-Free Post-Boss Ending & Remove Stage Labels
        // =====================================================================

        [UnityTest]
        public IEnumerator F12_LocalizationService_HasZeroForbiddenStageLabelsAcrossPortalZoneAndIntroKeys()
        {
            string[] keysToAudit =
            {
                "portalStage1Title", "portalStage1Sub", "portalStage1Act",
                "portalStage2Title", "portalStage2Sub", "portalStage2Act",
                "portalDojoTitle", "portalDojoSub", "portalDojoAct",
                "portalSummitLocked", "portalSolarRitualLocked",
                "zoneDojoTitle", "zoneDojoSub",
                "zoneS1IntroTitle", "zoneS1IntroSub",
                "zoneS2Z1Title", "zoneS2Z1Sub",
                "zoneBossTitle", "zoneBossSub",
                "bossWin", "deathRetryStage",
                "npcStoryPage1", "npcStoryPage2", "npcStoryPage3", "npcStoryPage4"
            };

            string[] langs = { "vi", "en" };
            foreach (string lang in langs)
            {
                SetLanguage(lang);
                yield return null;

                for (int i = 0; i < keysToAudit.Length; i++)
                {
                    if (!LocalizationService.TryGet(keysToAudit[i], out string val)) continue;
                    Assert.IsFalse(ContainsForbiddenStageOrSpoilerText(val),
                        $"LocalizationService['{keysToAudit[i]}'] ({lang}) contains forbidden Stage 1/2 label: '{val}'.");
                }
            }
        }

        [UnityTest]
        public IEnumerator F12_MainMenuDojoAndStagePortalsAndBanners_DisplayZeroStage1Or2Labels()
        {
            string[] langs = { "vi", "en" };
            string[] scenes = { "MainMenu", "ZenithUnity", "Stage1_MountainForest", "Stage2_SunburnRidge" };

            foreach (string lang in langs)
            {
                SetLanguage(lang);
                for (int s = 0; s < scenes.Length; s++)
                {
                    yield return LoadSceneAndWaitAsync(scenes[s]);
                    yield return new WaitForSecondsRealtime(0.25f);

                    var portals = UnityEngine.Object.FindObjectsByType<StageTransitionPortal>(FindObjectsInactive.Include);
                    for (int p = 0; p < portals.Length; p++)
                    {
                        portals[p].RefreshLabels();
                        Assert.IsFalse(ContainsForbiddenStageOrSpoilerText(portals[p].CurrentTitleDisplay),
                            $"Portal '{portals[p].name}' in '{scenes[s]}' ({lang}) shows forbidden Stage title: '{portals[p].CurrentTitleDisplay}'.");
                        Assert.IsFalse(ContainsForbiddenStageOrSpoilerText(portals[p].CurrentActionDisplay),
                            $"Portal '{portals[p].name}' in '{scenes[s]}' ({lang}) shows forbidden Stage action: '{portals[p].CurrentActionDisplay}'.");
                    }

                    var allTmp = UnityEngine.Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Exclude);
                    for (int t = 0; t < allTmp.Length; t++)
                    {
                        TMP_Text tmp = allTmp[t];
                        if (tmp == null || !tmp.gameObject.activeInHierarchy || string.IsNullOrWhiteSpace(tmp.text)) continue;
                        Assert.IsFalse(ContainsForbiddenStageOrSpoilerText(tmp.text),
                            $"Visible TMP_Text '{tmp.name}' in '{scenes[s]}' ({lang}) contains forbidden Stage 1/2 label: '{tmp.text}'.");
                    }
                }
            }
        }

        [UnityTest]
        public IEnumerator F12_IntroCutscenePlayer_IntroAndPostBossSequences_ContainZeroSpoilersOrStageLabels()
        {
            yield return LoadSceneAndWaitAsync("MainMenu");
            string[] langs = { "vi", "en" };

            foreach (string lang in langs)
            {
                SetLanguage(lang);

                bool introDone = false;
                IntroCutscenePlayer.PlayStandalone(() => introDone = true);
                yield return WaitRealtimeUntil(() => IntroCutscenePlayer.IsPlaying, 3f);

                for (int step = 0; step < 8 && IntroCutscenePlayer.IsPlaying; step++)
                {
                    string caption = IntroCutscenePlayer.ActiveInstance.CurrentCaptionText;
                    Assert.IsFalse(ContainsForbiddenStageOrSpoilerText(caption),
                        $"Intro beat {step} ({lang}) contains forbidden Stage label: '{caption}'.");

                    Canvas c = IntroCutscenePlayer.ActiveInstance.GetRootCanvas();
                    if (c != null)
                    {
                        foreach (TMP_Text t in c.GetComponentsInChildren<TMP_Text>(false))
                        {
                            Assert.IsFalse(ContainsForbiddenStageOrSpoilerText(t.text),
                                $"Intro UI text ({lang}) contains forbidden Stage label: '{t.text}'.");
                            Assert.IsFalse(ContainsPart2Spoiler(t.text),
                                $"Intro UI text ({lang}) leaked Part 2 spoiler: '{t.text}'.");
                        }
                    }

                    IntroCutscenePlayer.ActiveInstance.AdvancePanelForTest();
                    yield return new WaitForSecondsRealtime(0.12f);
                }

                if (IntroCutscenePlayer.IsPlaying) IntroCutscenePlayer.ActiveInstance.SkipForTest();
                yield return WaitRealtimeUntil(() => introDone && !IntroCutscenePlayer.IsPlaying, 5f);

                bool postDone = false;
                IntroCutscenePlayer.PlayPostBossInterludeStandalone(() => postDone = true);
                yield return WaitRealtimeUntil(() => IntroCutscenePlayer.IsPlaying, 3f);

                for (int step = 0; step < 5 && IntroCutscenePlayer.IsPlaying; step++)
                {
                    Canvas c = IntroCutscenePlayer.ActiveInstance.GetRootCanvas();
                    if (c != null)
                    {
                        foreach (TMP_Text t in c.GetComponentsInChildren<TMP_Text>(false))
                        {
                            Assert.IsFalse(ContainsForbiddenStageOrSpoilerText(t.text),
                                $"Post-Boss beat {step} ({lang}) contains forbidden Stage label: '{t.text}'.");
                            Assert.IsFalse(ContainsPart2Spoiler(t.text),
                                $"Post-Boss beat {step} ({lang}) leaked Part 2 spoiler: '{t.text}'.");
                        }
                    }

                    IntroCutscenePlayer.ActiveInstance.AdvancePanelForTest();
                    yield return new WaitForSecondsRealtime(0.12f);
                }

                if (IntroCutscenePlayer.IsPlaying) IntroCutscenePlayer.ActiveInstance.SkipForTest();
                yield return WaitRealtimeUntil(() => postDone && !IntroCutscenePlayer.IsPlaying, 5f);
            }
        }

        [UnityTest]
        public IEnumerator F12_BossOutcomeOverlayVictory_TriggersSpoilerFreeToBeContinuedEndingWithoutStage2Loop()
        {
            SetLanguage("en");
            yield return LoadSceneAndWaitAsync("LavaBossArena");

            var boss = UnityEngine.Object.FindAnyObjectByType<LavaBossController>();
            var overlay = UnityEngine.Object.FindAnyObjectByType<BossOutcomeOverlay>(FindObjectsInactive.Include);
            Assert.IsNotNull(boss);
            Assert.IsNotNull(overlay);

            yield return WaitRealtimeUntil(() => boss.CanReceiveCombatHit, 5f);
            boss.TakeCombatHit(Vector3.forward, 0f, 9999f, 0f, true, false);

            yield return WaitRealtimeUntil(
                () => overlay.Visible && overlay.panel != null && overlay.panel.alpha >= 0.9f,
                5f,
                "BossOutcomeOverlay did not appear after Boss defeat.");

            Assert.IsNotNull(overlay.continueJourney, "Victory continue/ending button missing.");
            Assert.IsTrue(overlay.continueJourney.gameObject.activeInHierarchy);

            IntroCutscenePlayer.SkipAutoPlayForTests = false;
            overlay.continueJourney.onClick.Invoke();

            yield return WaitRealtimeUntil(
                () => IntroCutscenePlayer.IsPlaying || SceneManager.GetActiveScene().name == "MainMenu",
                6f,
                "Victory ending did not trigger post-Boss ending cutscene or MainMenu transition.");

            bool sawToBeContinued = false;
            float deadline = Time.realtimeSinceStartup + 10f;
            while (IntroCutscenePlayer.IsPlaying && Time.realtimeSinceStartup < deadline)
            {
                Canvas c = IntroCutscenePlayer.ActiveInstance?.GetRootCanvas();
                if (c != null)
                {
                    foreach (TMP_Text t in c.GetComponentsInChildren<TMP_Text>(false))
                    {
                        if (t != null && !string.IsNullOrEmpty(t.text) &&
                            (t.text.IndexOf("To be continued", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             t.text.IndexOf("Còn tiếp", StringComparison.OrdinalIgnoreCase) >= 0))
                        {
                            sawToBeContinued = true;
                        }
                        Assert.IsFalse(ContainsPart2Spoiler(t.text), $"Ending leaked Part 2 spoiler: '{t.text}'.");
                    }
                }

                IntroCutscenePlayer.ActiveInstance?.AdvancePanelForTest();
                yield return new WaitForSecondsRealtime(0.15f);
            }

            yield return WaitRealtimeUntil(() => SceneManager.GetActiveScene().name != "LavaBossArena", 8f,
                "Post-Boss victory ending did not exit LavaBossArena.");

            Assert.AreNotEqual("Stage2_SunburnRidge", SceneManager.GetActiveScene().name,
                "Post-Boss victory must NOT loop back into Stage2_SunburnRidge.");
            Assert.IsTrue(sawToBeContinued || HasVisibleToBeContinuedInScene(),
                "Post-Boss ending must display spoiler-free 'To be continued...' / 'Còn tiếp...' hook.");
        }

        [UnityTest]
        public IEnumerator F12_PostBossVictoryEnding_TransitionsCleanlyToMainMenuPreservingDefeatedSaveState()
        {
            ZenithProgressionState.IsCampaignSession = true;
            yield return LoadSceneAndWaitAsync("LavaBossArena");

            var boss = UnityEngine.Object.FindAnyObjectByType<LavaBossController>();
            var overlay = UnityEngine.Object.FindAnyObjectByType<BossOutcomeOverlay>(FindObjectsInactive.Include);
            Assert.IsNotNull(boss);
            Assert.IsNotNull(overlay);

            yield return WaitRealtimeUntil(() => boss.CanReceiveCombatHit, 5f);
            boss.TakeCombatHit(Vector3.forward, 0f, 9999f, 0f, true, false);

            yield return WaitRealtimeUntil(
                () => overlay.Visible && overlay.panel != null && overlay.panel.alpha >= 0.9f,
                5f);

            Assert.IsTrue(ZenithProgressionState.HasDefeatedLavaBoss,
                "ZenithProgressionState.HasDefeatedLavaBoss must be true on victory.");

            IntroCutscenePlayer.SkipAutoPlayForTests = true;
            overlay.continueJourney.onClick.Invoke();

            yield return WaitRealtimeUntil(
                () => SceneManager.GetActiveScene().name == "MainMenu",
                8f,
                "Post-Boss victory ending must transition cleanly to MainMenu.");

            Assert.AreEqual(1f, Time.timeScale, 0.01f, "Time.timeScale was not restored after ending.");
            Assert.IsTrue(ZenithProgressionState.HasDefeatedLavaBoss,
                "HasDefeatedLavaBoss state was lost during ending transition.");
        }

        // =====================================================================
        // Feature 13: Trailer ZENITH_Trailer_v2.mp4 Production & CLI Guard
        // =====================================================================

        [UnityTest]
        public IEnumerator F13_AutoTrailerCapture_WithoutCliFlag_ExitsImmediatelyAndWritesZeroFrames()
        {
            Assert.IsFalse(System.Environment.GetCommandLineArgs().Contains("-recordZenithTrailer"),
                "Test runner unexpectedly launched with -recordZenithTrailer.");

            string framesDir = Path.Combine(ProjectRootPath, "Logs", "Trailer", "Frames");
            DateTime? latestWriteBefore = GetLatestFileWriteUtc(framesDir, "frame_*.png");

            var captureSuite = new AutoTrailerCapturePlayModeTests();
            var sw = Stopwatch.StartNew();
            yield return captureSuite.RecordFullZenithTrailerFramesWhenRequested();
            sw.Stop();

            Assert.Less(sw.Elapsed.TotalSeconds, 0.5,
                $"AutoTrailerCapture took {sw.Elapsed.TotalSeconds:0.###}s without -recordZenithTrailer; expected immediate exit.");

            DateTime? latestWriteAfter = GetLatestFileWriteUtc(framesDir, "frame_*.png");
            Assert.AreEqual(latestWriteBefore, latestWriteAfter,
                "AutoTrailerCapture modified trailer frames without -recordZenithTrailer.");
        }

        [UnityTest]
        public IEnumerator F13_TrailerCinemaDirector_DirectorModeHudHideAndTitleCard_WorkInPlayMode()
        {
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");
            yield return WaitRealtimeUntil(() => TrailerCinemaDirector.Instance != null, 5f);

            var director = TrailerCinemaDirector.Instance;
            TrailerCinemaDirector.EnableDirectorMode(true);
            Assert.IsTrue(TrailerCinemaDirector.IsDirectorModeEnabled);

            director.SetHudHidden(true);
            yield return null;
            Assert.IsTrue(TrailerCinemaDirector.IsHudHidden);

            director.ToggleTitleCard(true);
            yield return null;
            Assert.IsTrue(director.IsTitleCardVisible);
            Assert.IsNotNull(director.GetOverlayCanvas());

            director.ResetAll();
            TrailerCinemaDirector.EnableDirectorMode(false);
            yield return null;

            Assert.IsFalse(TrailerCinemaDirector.IsHudHidden);
            Assert.IsFalse(director.IsTitleCardVisible);
            Assert.IsFalse(TrailerCinemaDirector.IsDirectorModeEnabled);
            Assert.AreEqual(1f, Time.timeScale, 0.01f);
        }

        [UnityTest]
        public IEnumerator F13_RenderTrailerMp4Script_ExistsAndSupportsTrailerV2Output()
        {
            string scriptPath = Path.Combine(ProjectRootPath, "Tools", "render_trailer_mp4.py");
            Assert.IsTrue(File.Exists(scriptPath), "Tools/render_trailer_mp4.py missing.");

            string content = File.ReadAllText(scriptPath);
            StringAssert.Contains("ZENITH_Trailer_v2.mp4", content,
                "Tools/render_trailer_mp4.py must target or configure ZENITH_Trailer_v2.mp4.");
            StringAssert.Contains("imageio_ffmpeg", content);
            StringAssert.Contains("verify_mp4_streams", content);

            yield return null;
        }

        [UnityTest]
        public IEnumerator F13_TrailerV2OutputFile_ExistsNonEmptyWithValidMp4Signature()
        {
            string trailerPath = Path.Combine(ProjectRootPath, "Logs", "Trailer", "ZENITH_Trailer_v2.mp4");
            bool valid = HasValidMp4Signature(trailerPath, out long fileSize);
            Assert.IsTrue(valid, $"Valid MP4 trailer not found at '{trailerPath}' (size={fileSize}).");
            Assert.Greater(fileSize, 0L, "ZENITH_Trailer_v2.mp4 must have file size > 0.");

            yield return null;
        }

        [UnityTest]
        public IEnumerator F13_AutoTrailerCaptureScript_CoversStage1Stage2BossInkHudAndEndingBehindCliGuard()
        {
            string scriptPath = Path.Combine(ProjectRootPath, "Assets", "Tests", "PlayMode", "AutoTrailerCapturePlayModeTests.cs");
            Assert.IsTrue(File.Exists(scriptPath), "AutoTrailerCapturePlayModeTests.cs missing.");

            string source = File.ReadAllText(scriptPath);
            StringAssert.Contains("-recordZenithTrailer", source);
            StringAssert.Contains("Stage1_MountainForest", source);
            StringAssert.Contains("Stage2_SunburnRidge", source,
                "Trailer v2 capture script must include Stage2_SunburnRidge.");
            StringAssert.Contains("LavaBossArena", source);
            Assert.IsTrue(
                source.Contains("ZenithGameplayHUD") || source.Contains("Skill"),
                "Trailer v2 capture script must showcase Ink & Ember UI / Skill HUD.");
            Assert.IsTrue(
                source.Contains("To be continued") || source.Contains("PostBoss") || source.Contains("ToggleTitleCard"),
                "Trailer v2 capture script must include the spoiler-free ending / title card beat.");

            yield return null;
        }

        // =====================================================================
        // R5 Preservation Gate
        // =====================================================================

        [UnityTest]
        public IEnumerator R5_PreservedSaveReliabilityTerrainAssetAndAlwaysAnimate_RemainIntact()
        {
            string terrainPath = Path.Combine(ProjectRootPath, "Assets", "Materials", "Stage2", "Stage2_SunburnTerrainData.asset");
            Assert.IsTrue(File.Exists(terrainPath), "Stage2_SunburnTerrainData.asset missing.");
            Assert.AreEqual(3583084L, new FileInfo(terrainPath).Length,
                "Stage2_SunburnTerrainData.asset byte length must match preserved R5 asset (3,583,084 bytes).");

            string saveServicePath = Path.Combine(ProjectRootPath, "Assets", "Scripts", "Inventory", "ZenithSaveService.cs");
            Assert.IsTrue(File.Exists(saveServicePath));
            string saveSource = File.ReadAllText(saveServicePath);
            StringAssert.Contains("File.Replace", saveSource, "R5 atomic save File.Replace must remain intact.");
            StringAssert.Contains(".bak", saveSource, "R5 .bak backup save must remain intact.");

            string lifecyclePath = Path.Combine(ProjectRootPath, "Assets", "Scripts", "Inventory", "ZenithSaveLifecycle.cs");
            Assert.IsTrue(File.Exists(lifecyclePath), "R5 ZenithSaveLifecycle.cs must remain intact.");

            yield return LoadSceneAndWaitAsync("ZenithUnity");
            PlayerController player = FindPlayer();
            Assert.IsNotNull(player?.GrabAnimator);
            Assert.AreEqual(AnimatorCullingMode.AlwaysAnimate, player.GrabAnimator.cullingMode,
                "R5 PlayerController AnimatorCullingMode.AlwaysAnimate must remain intact.");
        }

        // =====================================================================
        // Helpers
        // =====================================================================

        private static bool ContainsPart2Spoiler(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            return Regex.IsMatch(text, @"\b(?:Part\s*2|Phần\s*2|Sequel|Secret\s*Boss|Final\s*Boss|Nham\s*Ma)\b",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }

        private static bool HasVisibleToBeContinuedInScene()
        {
            var texts = UnityEngine.Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Exclude);
            for (int i = 0; i < texts.Length; i++)
            {
                TMP_Text t = texts[i];
                if (t == null || string.IsNullOrEmpty(t.text)) continue;
                if (t.text.IndexOf("To be continued", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    t.text.IndexOf("Còn tiếp", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }
            return false;
        }

        private static DateTime? GetLatestFileWriteUtc(string dir, string pattern)
        {
            if (!Directory.Exists(dir)) return null;
            var files = Directory.GetFiles(dir, pattern);
            if (files.Length == 0) return null;
            DateTime latest = DateTime.MinValue;
            for (int i = 0; i < files.Length; i++)
            {
                DateTime wt = File.GetLastWriteTimeUtc(files[i]);
                if (wt > latest) latest = wt;
            }
            return latest;
        }
    }
}
