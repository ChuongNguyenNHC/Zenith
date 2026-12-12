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
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Zenith.E2E
{
    [TestFixture]
    public sealed class Tier2_UICutsceneTrailerBoundaryE2ETests : E2ETestBase
    {
        public override void TearDown()
        {
            MobileTouchControlsUI.ForceEnableForTests = false;
            base.TearDown();
        }

        // =====================================================================
        // Feature 7 BVA (5 tests)
        // =====================================================================

        [UnityTest]
        public IEnumerator F7_BVA_LootToastDynamicCard_HasZeroGoldBordersAndTransparentBlackInk()
        {
            yield return LoadSceneAndWaitAsync("ZenithUnity");

            LootToastUI toast = LootToastUI.EnsureInstance();
            Assert.IsNotNull(toast);

            PlayerInventoryService.GrantLoot(
                new LootPayload
                {
                    gold = 250,
                    stoneTier1 = 3,
                    stoneTier2 = 1,
                    herbalPoultice = 1,
                    unlockAccessoryId = "jade_pendant"
                },
                "BVA Loot Card",
                ChestTier.Boss);
            yield return new WaitForSecondsRealtime(0.25f);

            Assert.Greater(toast.ActiveToastCount, 0);
            AssertNoGoldBordersOnImages(toast.gameObject, "LootToastDynamicCard", allowCoinOrTrail: true);

            bool hasTransparentBlack = toast.GetComponentsInChildren<Image>(false)
                .Any(img => img != null && img.enabled && IsTransparentBlackColor(img.color));
            Assert.IsTrue(hasTransparentBlack, "Dynamic LootToastCard must use transparent black fill.");

            bool hasInk = toast.GetComponentsInChildren<Graphic>(false)
                .Any(g => g != null && g.enabled && HasInkSplashVisual(g));
            Assert.IsTrue(hasInk, "Dynamic LootToastCard must use Ink Splash artwork.");
        }

        [UnityTest]
        public IEnumerator F7_BVA_ZoneTitleBannerToast_HasZeroGoldBordersAndNoLiberationSans()
        {
            yield return LoadSceneAndWaitAsync("ZenithUnity");

            ZoneTitleBannerUI.ShowToast("THUNG LŨNG RỪNG NÚI", "Sơn Môn Cốc");
            yield return new WaitForSecondsRealtime(0.25f);

            var banner = ZoneTitleBannerUI.Instance;
            Assert.IsNotNull(banner);

            var images = banner.GetComponentsInChildren<Image>(false);
            for (int i = 0; i < images.Length; i++)
            {
                if (images[i] == null || !images[i].enabled) continue;
                Assert.IsFalse(IsGoldOrOrangeColor(images[i].color),
                    $"ZoneTitleBannerUI Image '{images[i].name}' uses legacy gold/orange color {images[i].color}.");
            }

            var texts = banner.GetComponentsInChildren<TMP_Text>(false);
            for (int i = 0; i < texts.Length; i++)
            {
                if (texts[i] == null || string.IsNullOrWhiteSpace(texts[i].text)) continue;
                Assert.IsFalse(IsGoldOrOrangeColor(texts[i].color),
                    $"ZoneTitleBannerUI TMP '{texts[i].name}' uses legacy gold/orange color {texts[i].color}.");
                AssertTmpCleanAndNoFallback(texts[i], $"ZoneTitleBannerUI.{texts[i].name}");
            }
        }

        [UnityTest]
        public IEnumerator F7_BVA_MobileTouchControlsForcedEnable_HasZeroGoldRimAndTransparentBlack()
        {
            MobileTouchControlsUI.ForceEnableForTests = true;
            try
            {
                yield return LoadSceneAndWaitAsync("ZenithUnity");
                yield return WaitRealtimeUntil(() => MobileTouchControlsUI.Instance != null, 5f,
                    "MobileTouchControlsUI did not spawn when ForceEnableForTests=true.");

                var touchUi = MobileTouchControlsUI.Instance;
                AssertNoGoldBordersOnImages(touchUi.gameObject, "MobileTouchControlsUI", allowCoinOrTrail: false);

                bool hasTransparentBlack = touchUi.GetComponentsInChildren<Image>(false)
                    .Any(img => img != null && img.enabled && IsTransparentBlackColor(img.color));
                Assert.IsTrue(hasTransparentBlack, "MobileTouchControlsUI must use transparent black panels.");
            }
            finally
            {
                MobileTouchControlsUI.ForceEnableForTests = false;
                if (MobileTouchControlsUI.Instance != null)
                {
                    UnityEngine.Object.Destroy(MobileTouchControlsUI.Instance.gameObject);
                }
            }
        }

        [UnityTest]
        public IEnumerator F7_BVA_BossHudCritCounterBanner_HasZeroGoldColorOverride()
        {
            yield return LoadSceneAndWaitAsync("LavaBossArena");

            var bossHud = UnityEngine.Object.FindAnyObjectByType<BossHUDController>(FindObjectsInactive.Include);
            Assert.IsNotNull(bossHud);
            Assert.IsNotNull(bossHud.banner, "BossHUDController.banner TMP_Text missing.");

            bossHud.SendMessage("ShowCritical", SendMessageOptions.DontRequireReceiver);
            yield return null;

            Assert.IsFalse(IsGoldOrOrangeColor(bossHud.banner.color),
                $"BossHUDController critCounter banner still uses gold/orange override {bossHud.banner.color}.");
        }

        [UnityTest]
        public IEnumerator F7_BVA_ZenithKeybindRowListeningPulse_UsesInkAndEmberNotGold()
        {
            yield return LoadSceneAndWaitAsync("MainMenu");
            var menu = UnityEngine.Object.FindAnyObjectByType<MainMenuController>();
            menu.options.onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.28f);

            menu.settings.ShowTab(1);
            yield return null;

            ZenithKeybindRow row = menu.settings.content.GetComponentInChildren<ZenithKeybindRow>(true);
            Assert.IsNotNull(row, "ZenithKeybindRow missing in Controls tab.");

            try
            {
                row.button.onClick.Invoke();
                for (int frame = 0; frame < 3; frame++)
                {
                    yield return null;
                    Assert.IsFalse(IsGoldOrOrangeColor(row.button.image.color),
                        $"ZenithKeybindRow listening pulse flashed gold/orange {row.button.image.color}.");
                }
            }
            finally
            {
                KeybindRebindService.Cancel();
            }
        }

        // =====================================================================
        // Feature 8 BVA (5 tests)
        // =====================================================================

        [UnityTest]
        public IEnumerator F8_BVA_SliderAtMinimumZeroPercent_DisplaysFormattedMinWithWhiteTiltedHandle()
        {
            yield return LoadSceneAndWaitAsync("MainMenu");
            var menu = UnityEngine.Object.FindAnyObjectByType<MainMenuController>();
            menu.options.onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.28f);
            menu.settings.ShowTab(2);
            yield return null;

            ZenithSliderControl master = menu.settings.content.GetComponentsInChildren<ZenithSliderControl>(true)[0];
            master.slider.value = master.slider.minValue;
            yield return null;

            Assert.AreEqual(0f, GameSettingsService.Data.masterVolume, 0.001f);
            StringAssert.Contains("0", master.value.text);
            Assert.IsTrue(IsSliderWhiteAndTilted(master, out string diag), diag);
        }

        [UnityTest]
        public IEnumerator F8_BVA_SliderAtMaximumHundredPercent_DisplaysFormattedMaxWithWhiteTiltedHandle()
        {
            yield return LoadSceneAndWaitAsync("MainMenu");
            var menu = UnityEngine.Object.FindAnyObjectByType<MainMenuController>();
            menu.options.onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.28f);
            menu.settings.ShowTab(2);
            yield return null;

            ZenithSliderControl master = menu.settings.content.GetComponentsInChildren<ZenithSliderControl>(true)[0];
            master.slider.value = master.slider.maxValue;
            yield return null;

            Assert.AreEqual(1f, GameSettingsService.Data.masterVolume, 0.001f);
            StringAssert.Contains("100", master.value.text);
            Assert.IsTrue(IsSliderWhiteAndTilted(master, out string diag), diag);
        }

        [UnityTest]
        public IEnumerator F8_BVA_SliderAtMidRangeDefault_DisplaysExpectedDefaultValue()
        {
            yield return LoadSceneAndWaitAsync("MainMenu");
            var menu = UnityEngine.Object.FindAnyObjectByType<MainMenuController>();
            menu.options.onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.28f);
            menu.settings.ShowTab(2);
            yield return null;

            ZenithSliderControl[] audioSliders = menu.settings.content.GetComponentsInChildren<ZenithSliderControl>(true);
            Assert.AreEqual(3, audioSliders.Length);
            ZenithSliderControl bgm = audioSliders[1];

            Assert.AreEqual(0.8f, bgm.slider.value, 0.01f);
            StringAssert.Contains("80", bgm.value.text);
            Assert.IsTrue(IsSliderWhiteAndTilted(bgm, out string diag), diag);
        }

        [UnityTest]
        public IEnumerator F8_BVA_ResetAllSettingsSliders_PreservesWhiteTrackFillAndTiltedRectHandle()
        {
            yield return LoadSceneAndWaitAsync("MainMenu");
            var menu = UnityEngine.Object.FindAnyObjectByType<MainMenuController>();
            menu.options.onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.28f);

            int[] sliderTabs = { 0, 2, 3 };
            foreach (int t in sliderTabs)
            {
                menu.settings.ShowTab(t);
                yield return null;
                ZenithSliderControl[] sliders = menu.settings.content.GetComponentsInChildren<ZenithSliderControl>(true);
                foreach (var s in sliders)
                {
                    s.slider.value = (s.slider.minValue + s.slider.maxValue) * 0.5f;
                    yield return null;
                    Assert.IsTrue(IsSliderWhiteAndTilted(s, out string diag), $"Tab {t} '{s.name}': {diag}");
                }
            }

            // Reset defaults & re-open to verify clean restoration
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(new GameSettingsData()), GameSettingsService.Data);
            GameSettingsService.Apply();
            foreach (int t in sliderTabs)
            {
                menu.settings.ShowTab(t);
                yield return null;
                ZenithSliderControl[] sliders = menu.settings.content.GetComponentsInChildren<ZenithSliderControl>(true);
                foreach (var s in sliders)
                {
                    Assert.IsTrue(IsSliderWhiteAndTilted(s, out string diag), $"Post-reset Tab {t} '{s.name}': {diag}");
                }
            }
        }

        [UnityTest]
        public IEnumerator F8_BVA_HudScaleMinAndMaxBounds_KeepHudAndSlidersUnclipped()
        {
            yield return LoadSceneAndWaitAsync("ZenithUnity");
            var pause = PauseMenuController.Instance;
            Assert.IsNotNull(pause);

            pause.Pause();
            yield return new WaitForSecondsRealtime(0.28f);
            pause.settingsButton.onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.28f);
            pause.settings.ShowTab(3);
            yield return null;

            ZenithSliderControl hudSlider = pause.settings.content.GetComponentsInChildren<ZenithSliderControl>(true)[0];
            float[] bounds = { hudSlider.slider.minValue, hudSlider.slider.maxValue };
            foreach (float target in bounds)
            {
                hudSlider.slider.value = target;
                yield return null;
                Assert.IsTrue(IsSliderWhiteAndTilted(hudSlider, out string diag), $"hudScale={target}: {diag}");
                AssertTmpCleanAndNoFallback(hudSlider.value, $"hudScale={target}");
            }

            pause.settings.Close();
            yield return new WaitForSecondsRealtime(0.28f);
            pause.Resume();
            yield return null;

            Assert.IsNotNull(ZenithGameplayHUD.Instance?.VitalsRect);
            Assert.AreEqual(hudSlider.slider.maxValue, ZenithGameplayHUD.Instance.VitalsRect.localScale.x, 0.03f);
        }

        // =====================================================================
        // Feature 9 BVA (5 tests)
        // =====================================================================

        [UnityTest]
        public IEnumerator F9_BVA_ZeroEquippedSkills_HudSkillBarEmpty()
        {
            yield return LoadSceneAndWaitAsync("ZenithUnity");
            PlayerController player = FindPlayer();
            PlayerSkillService.ResetToDefaults(true);
            player.SyncSkillSlotsFromService();
            yield return null;
            yield return null;

            Assert.AreEqual(0, FindHudSkillSlotObjects().Count);
            Assert.AreEqual(0, ZenithGameplayHUD.Instance.ActiveSkillSlotCount);
        }

        [UnityTest]
        public IEnumerator F9_BVA_SingleSkillInLastSlotV_RendersOneVisibleSlotWithVKeycap()
        {
            yield return LoadSceneAndWaitAsync("ZenithUnity");
            PlayerController player = FindPlayer();

            PlayerSkillService.ResetToDefaults(true);
            PlayerSkillService.GrantSkillForTests("super_blast", 7); // Slot 7 = V
            player.SyncSkillSlotsFromService();
            yield return null;
            yield return null;

            List<GameObject> slots = FindHudSkillSlotObjects();
            Assert.AreEqual(1, slots.Count, "Equipping only slot 7 (V) must show exactly 1 HUD slot.");
            Assert.IsTrue(TryFindSkillCooldownVisuals(slots[0], out _, out _, out TMP_Text keycap));
            Assert.AreEqual("V", keycap.text.Trim().ToUpperInvariant());
        }

        [UnityTest]
        public IEnumerator F9_BVA_AllAvailableSkillsEquippedAcrossEightSlots_RendersExactEquippedCount()
        {
            yield return LoadSceneAndWaitAsync("ZenithUnity");
            PlayerController player = FindPlayer();

            PlayerSkillService.ResetToDefaults(true);
            var allSkills = PlayerSkillService.AllSkills;
            Assert.GreaterOrEqual(allSkills.Count, 6);

            int[] targetSlots = { 0, 1, 2, 4, 6, 7 }; // Q, F, G, Z, C, V leaving 2 unequipped gaps
            int equipCount = Mathf.Min(allSkills.Count, targetSlots.Length);
            for (int i = 0; i < equipCount; i++)
            {
                PlayerSkillService.GrantSkillForTests(allSkills[i].skillId, targetSlots[i]);
            }
            player.SyncSkillSlotsFromService();
            yield return null;
            yield return null;

            List<GameObject> slots = FindHudSkillSlotObjects();
            Assert.AreEqual(equipCount, slots.Count,
                $"HUD must render exactly {equipCount} equipped skill slots without rendering empty gaps.");
            Assert.AreEqual(equipCount, ZenithGameplayHUD.Instance.ActiveSkillSlotCount);
        }

        [UnityTest]
        public IEnumerator F9_BVA_CastingSkillWhileOnCooldown_DoesNotResetActiveSweepOrTimer()
        {
            yield return LoadSceneAndWaitAsync("ZenithUnity");
            PlayerController player = FindPlayer();

            PlayerSkillService.ResetToDefaults(true);
            PlayerSkillService.GrantSkillForTests("five_inch_punch", 0);
            player.SyncSkillSlotsFromService();
            yield return null;

            Assert.IsTrue(player.UseSkill(0));
            yield return new WaitForSecondsRealtime(0.45f);

            List<GameObject> slots = FindHudSkillSlotObjects();
            Assert.AreEqual(1, slots.Count);
            Assert.IsTrue(TryFindSkillCooldownVisuals(slots[0], out Image sweep, out _, out _));

            float fillBefore = sweep.fillAmount;
            float cdBefore = player.GetSkillSlot(0).CooldownRemaining;
            Assert.Greater(cdBefore, 0.5f);

            bool recast = player.UseSkill(0);
            Assert.IsFalse(recast, "Casting skill while on cooldown must fail.");
            yield return null;

            Assert.LessOrEqual(sweep.fillAmount, fillBefore + 0.01f,
                "Failed recast during cooldown must not reset sweep back to 1.0.");
        }

        [UnityTest]
        public IEnumerator F9_BVA_CooldownReachingZero_ClearsSweepFillAndHidesCountdownText()
        {
            yield return LoadSceneAndWaitAsync("ZenithUnity");
            PlayerController player = FindPlayer();

            PlayerSkillService.ResetToDefaults(true);
            PlayerSkillService.GrantSkillForTests("five_inch_punch", 0);
            player.SyncSkillSlotsFromService();
            yield return null;

            Assert.IsTrue(player.UseSkill(0));
            yield return null;

            List<GameObject> slots = FindHudSkillSlotObjects();
            Assert.AreEqual(1, slots.Count);
            Assert.IsTrue(TryFindSkillCooldownVisuals(slots[0], out Image sweep, out TMP_Text secText, out _));
            Assert.Greater(sweep.fillAmount, 0.5f);

            try
            {
                Time.timeScale = 5f;
                yield return WaitRealtimeUntil(() => player.GetSkillSlot(0).CooldownRemaining <= 0.01f, 3f,
                    "Skill cooldown did not expire under accelerated timeScale.");
            }
            finally
            {
                Time.timeScale = 1f;
            }

            yield return null;
            yield return null;

            Assert.LessOrEqual(sweep.fillAmount, 0.01f, "Sweep fillAmount must be 0 when cooldown reaches 0.");
            bool cleared = !secText.gameObject.activeInHierarchy || string.IsNullOrWhiteSpace(secText.text);
            Assert.IsTrue(cleared, $"Countdown text must hide/clear at cooldown=0, got '{secText.text}'.");
        }

        // =====================================================================
        // Feature 10 BVA (5 tests)
        // =====================================================================

        [UnityTest]
        public IEnumerator F10_BVA_MidGameplayHudLanguageToggleViEnVi_UpdatesCleanly()
        {
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");
            yield return WaitRealtimeUntil(
                () => ZenithGameplayHUD.Instance != null && ZenithQuestTrackerUI.Instance != null,
                10f);

            PlayerSkillService.GrantSkillForTests("five_inch_punch", 0);
            FindPlayer().SyncSkillSlotsFromService();

            string[] cycle = { "vi", "en", "vi" };
            foreach (string lang in cycle)
            {
                SetLanguage(lang);
                yield return null;
                AssertAllTmpClean(ZenithGameplayHUD.Instance.gameObject, $"MidGameplay HUD ({lang})");
                AssertAllTmpClean(ZenithQuestTrackerUI.Instance.gameObject, $"MidGameplay Quest ({lang})");
            }
        }

        [UnityTest]
        public IEnumerator F10_BVA_SettingsPanelOpenLanguageSwitch_UpdatesAllTabsCleanly()
        {
            yield return LoadSceneAndWaitAsync("MainMenu");
            var menu = UnityEngine.Object.FindAnyObjectByType<MainMenuController>();
            menu.options.onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.28f);

            SetLanguage("vi");
            yield return null;
            string viHeading = menu.settings.sheet.GetComponentInChildren<TMP_Text>().text;

            SetLanguage("en");
            yield return null;
            string enHeading = menu.settings.sheet.GetComponentInChildren<TMP_Text>().text;
            Assert.AreNotEqual(viHeading, enHeading);

            for (int t = 0; t < 4; t++)
            {
                menu.settings.ShowTab(t);
                yield return null;
                AssertAllTmpClean(menu.settings.gameObject, $"OpenSettingsSwitch EN Tab {t}");
            }
        }

        [UnityTest]
        public IEnumerator F10_BVA_PauseMenuOpenLanguageSwitch_UpdatesButtonsCleanly()
        {
            yield return LoadSceneAndWaitAsync("ZenithUnity");
            var pause = PauseMenuController.Instance;
            pause.Pause();
            yield return new WaitForSecondsRealtime(0.28f);

            SetLanguage("vi");
            yield return null;
            string viResume = pause.resumeButton.GetComponentInChildren<TMP_Text>().text;
            AssertAllTmpClean(pause.menu, "PauseMenu Open VI");

            SetLanguage("en");
            yield return null;
            string enResume = pause.resumeButton.GetComponentInChildren<TMP_Text>().text;
            Assert.AreNotEqual(viResume, enResume, "PauseMenu resume button did not update when language switched while open.");
            AssertAllTmpClean(pause.menu, "PauseMenu Open EN");
        }

        [UnityTest]
        public IEnumerator F10_BVA_InventoryPanelOpenLanguageSwitch_UpdatesAllTabsCleanly()
        {
            yield return LoadSceneAndWaitAsync("ZenithUnity");
            PlayerController player = FindPlayer();
            InventoryPanelUI inv = InventoryPanelUI.EnsureInstance();

            player.SetInventoryOpen(true);
            yield return new WaitForSecondsRealtime(0.25f);

            string[] langs = { "vi", "en" };
            foreach (string lang in langs)
            {
                SetLanguage(lang);
                yield return null;
                for (int tab = 0; tab < 4; tab++)
                {
                    inv.SelectTab(tab);
                    yield return null;
                    AssertAllTmpClean(inv.gameObject, $"InventoryOpenSwitch Tab {tab} ({lang})");
                }
            }
        }

        [UnityTest]
        public IEnumerator F10_BVA_LongVietnameseStringsAndMissingKeyFallback_NeverOverflowOrUseLiberationSans()
        {
            yield return LoadSceneAndWaitAsync("ZenithUnity");
            SetLanguage("vi");
            yield return null;

            string missing = LocalizationService.Get("__non_existent_bva_key__");
            Assert.AreEqual("__non_existent_bva_key__", missing);

            ZoneTitleBannerUI.ShowToast(
                "THIÊN ĐỈNH ĐẠI ĐỊA · CỬU TRÙNG LIỆT NHẬT",
                "Ánh sáng bất động thiêu đốt tầng mây nhưng võ tâm vẫn giữ trọn sự tĩnh lặng");
            yield return new WaitForSecondsRealtime(0.25f);

            Assert.IsNotNull(ZoneTitleBannerUI.Instance);
            AssertAllTmpClean(ZoneTitleBannerUI.Instance.gameObject, "LongVietnameseBanner");
        }

        // =====================================================================
        // Feature 11 BVA (5 tests)
        // =====================================================================

        [UnityTest]
        public IEnumerator F11_BVA_IntroCutsceneRapidAdvancePanelForTest_CompletesAllBeatsCleanly()
        {
            yield return LoadSceneAndWaitAsync("MainMenu");
            bool finished = false;
            IntroCutscenePlayer.PlayStandalone(() => finished = true);
            yield return WaitRealtimeUntil(() => IntroCutscenePlayer.IsPlaying, 3f);

            for (int i = 0; i < 12 && IntroCutscenePlayer.IsPlaying; i++)
            {
                IntroCutscenePlayer.ActiveInstance.AdvancePanelForTest();
                yield return null;
                yield return null;
            }

            yield return WaitRealtimeUntil(() => finished && !IntroCutscenePlayer.IsPlaying, 5f,
                "Rapid AdvancePanelForTest did not finish IntroCutscenePlayer cleanly.");
        }

        [UnityTest]
        public IEnumerator F11_BVA_IntroCutsceneImmediateSkipOnPanelZero_ExitsCleanly()
        {
            yield return LoadSceneAndWaitAsync("MainMenu");
            bool finished = false;
            IntroCutscenePlayer.PlayStandalone(() => finished = true);
            yield return WaitRealtimeUntil(() => IntroCutscenePlayer.IsPlaying, 3f);

            Assert.AreEqual(0, IntroCutscenePlayer.ActiveInstance.CurrentPanelIndex);
            IntroCutscenePlayer.ActiveInstance.SkipForTest();

            yield return WaitRealtimeUntil(() => finished && !IntroCutscenePlayer.IsPlaying, 4f,
                "Immediate SkipForTest on panel 0 did not exit cleanly.");
            Assert.AreEqual(1f, Time.timeScale, 0.01f);
        }

        [UnityTest]
        public IEnumerator F11_BVA_IntroCutscenePlayStandalone_InvokesCompletionCallback()
        {
            yield return LoadSceneAndWaitAsync("MainMenu");
            int callbackCount = 0;
            IntroCutscenePlayer.PlayStandalone(() => callbackCount++);
            yield return WaitRealtimeUntil(() => IntroCutscenePlayer.IsPlaying, 3f);

            IntroCutscenePlayer.ActiveInstance.SkipForTest();
            yield return WaitRealtimeUntil(() => !IntroCutscenePlayer.IsPlaying, 4f);
            yield return null;

            Assert.AreEqual(1, callbackCount, "PlayStandalone must invoke completion callback exactly once.");
        }

        [UnityTest]
        public IEnumerator F11_BVA_PostBossInterludeStandalone_InvokesCompletionCallback()
        {
            yield return LoadSceneAndWaitAsync("MainMenu");
            int callbackCount = 0;
            IntroCutscenePlayer.PlayPostBossInterludeStandalone(() => callbackCount++);
            yield return WaitRealtimeUntil(() => IntroCutscenePlayer.IsPlaying, 3f);

            IntroCutscenePlayer.ActiveInstance.SkipForTest();
            yield return WaitRealtimeUntil(() => !IntroCutscenePlayer.IsPlaying, 4f);
            yield return null;

            Assert.AreEqual(1, callbackCount, "PlayPostBossInterludeStandalone must invoke completion callback exactly once.");
        }

        [UnityTest]
        public IEnumerator F11_BVA_EditorAndScenesDirectories_ContainZeroLegacyMCRiggedReferences()
        {
            string editorDir = Path.Combine(ProjectRootPath, "Assets", "Editor");
            string scenesDir = Path.Combine(ProjectRootPath, "Assets", "Scenes");

            foreach (string cs in Directory.GetFiles(editorDir, "*.cs", SearchOption.AllDirectories))
            {
                string text = File.ReadAllText(cs);
                Assert.IsFalse(text.Contains("MC-rigged"),
                    $"Editor script '{cs}' still references legacy MC-rigged.");
            }

            foreach (string unity in Directory.GetFiles(scenesDir, "*.unity", SearchOption.AllDirectories))
            {
                string text = File.ReadAllText(unity);
                Assert.IsFalse(text.Contains("dc7d2430339b2154ebc0c0c6295e32c2"),
                    $"Scene '{unity}' still references legacy MC-rigged GUID.");
            }

            yield return null;
        }

        // =====================================================================
        // Feature 12 BVA (5 tests)
        // =====================================================================

        [UnityTest]
        public IEnumerator F12_BVA_ZenithUnityPortals_ContainZeroStageLabelsInViAndEn()
        {
            yield return AssertScenePortalsHaveNoStageLabelsAsync("ZenithUnity");
        }

        [UnityTest]
        public IEnumerator F12_BVA_Stage1Portals_ContainZeroStageLabelsInViAndEn()
        {
            yield return AssertScenePortalsHaveNoStageLabelsAsync("Stage1_MountainForest");
        }

        [UnityTest]
        public IEnumerator F12_BVA_Stage2Portals_ContainZeroStageLabelsInViAndEn()
        {
            yield return AssertScenePortalsHaveNoStageLabelsAsync("Stage2_SunburnRidge");
        }

        [UnityTest]
        public IEnumerator F12_BVA_BossOutcomeVictoryEnding_ShowsToBeContinuedInEnAndConTiepInVi()
        {
            string[] langs = { "en", "vi" };
            string[] expectedFragments = { "To be continued", "Còn tiếp" };

            for (int i = 0; i < langs.Length; i++)
            {
                SetLanguage(langs[i]);
                yield return LoadSceneAndWaitAsync("LavaBossArena");

                var boss = UnityEngine.Object.FindAnyObjectByType<LavaBossController>();
                var overlay = UnityEngine.Object.FindAnyObjectByType<BossOutcomeOverlay>(FindObjectsInactive.Include);
                Assert.IsNotNull(boss);
                Assert.IsNotNull(overlay);

                yield return WaitRealtimeUntil(() => boss.CanReceiveCombatHit, 5f);
                boss.TakeCombatHit(Vector3.forward, 0f, 9999f, 0f, true, false);
                yield return WaitRealtimeUntil(() => overlay.Visible && overlay.panel.alpha >= 0.9f, 5f);

                IntroCutscenePlayer.SkipAutoPlayForTests = false;
                overlay.continueJourney.onClick.Invoke();

                bool found = false;
                float deadline = Time.realtimeSinceStartup + 8f;
                while (Time.realtimeSinceStartup < deadline && SceneManager.GetActiveScene().name == "LavaBossArena")
                {
                    var allTmp = UnityEngine.Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Exclude);
                    for (int t = 0; t < allTmp.Length; t++)
                    {
                        if (allTmp[t] != null && !string.IsNullOrEmpty(allTmp[t].text) &&
                            allTmp[t].text.IndexOf(expectedFragments[i], StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            found = true;
                        }
                    }

                    if (IntroCutscenePlayer.IsPlaying)
                    {
                        IntroCutscenePlayer.ActiveInstance?.AdvancePanelForTest();
                    }
                    yield return new WaitForSecondsRealtime(0.15f);
                }

                Assert.IsTrue(found,
                    $"Post-Boss victory ending in '{langs[i]}' did not display '{expectedFragments[i]}'.");
            }
        }

        [UnityTest]
        public IEnumerator F12_BVA_StoryBibleAndIntroDocs_ContainZeroStage1Or2SpoilersInOpeningSections()
        {
            string biblePath = Path.Combine(ProjectRootPath, "Docs", "ZENITH_STORY_BIBLE.md");
            Assert.IsTrue(File.Exists(biblePath));
            string bible = File.ReadAllText(biblePath);

            // Opening beats table (Section 5) must not leak Stage 1/2 or Nham Ma
            int sec5 = bible.IndexOf("## 5.", StringComparison.Ordinal);
            int sec6 = bible.IndexOf("## 6.", StringComparison.Ordinal);
            if (sec5 >= 0 && sec6 > sec5)
            {
                string openingSection = bible.Substring(sec5, sec6 - sec5);
                Assert.IsFalse(ContainsForbiddenStageOrSpoilerText(openingSection),
                    "ZENITH_STORY_BIBLE.md Section 5 contains forbidden Stage 1/2 label.");
                Assert.IsFalse(openingSection.IndexOf("Nham Ma", StringComparison.OrdinalIgnoreCase) >= 0,
                    "ZENITH_STORY_BIBLE.md Section 5 spoils Nham Ma.");
            }

            yield return null;
        }

        // =====================================================================
        // Feature 13 BVA (5 tests)
        // =====================================================================

        [UnityTest]
        public IEnumerator F13_BVA_CommandLineArgsInDefaultRun_DoNotContainRecordZenithTrailer()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            Assert.IsFalse(args.Contains("-recordZenithTrailer"),
                "Default test execution must NEVER include -recordZenithTrailer.");
            yield return null;
        }

        [UnityTest]
        public IEnumerator F13_BVA_TrailerCinemaDirectorResetAll_RestoresHudTimeScaleAndCamera()
        {
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");
            yield return WaitRealtimeUntil(() => TrailerCinemaDirector.Instance != null, 5f);

            var director = TrailerCinemaDirector.Instance;
            TrailerCinemaDirector.EnableDirectorMode(true);
            director.SetHudHidden(true);
            director.SetSlowMotion(0.25f);
            director.ToggleFreeCam();
            director.ToggleTitleCard(true);
            yield return null;

            director.ResetAll();
            TrailerCinemaDirector.EnableDirectorMode(false);
            yield return null;

            Assert.IsFalse(TrailerCinemaDirector.IsHudHidden);
            Assert.IsFalse(director.IsFreeCamActive);
            Assert.IsFalse(director.IsTitleCardVisible);
            Assert.AreEqual(1f, Time.timeScale, 0.01f);

            var followCam = UnityEngine.Object.FindAnyObjectByType<ThirdPersonCamera>();
            Assert.IsTrue(followCam == null || followCam.enabled,
                "TrailerCinemaDirector.ResetAll() did not restore ThirdPersonCamera.");
        }

        [UnityTest]
        public IEnumerator F13_BVA_TrailerV2FileSize_AtLeastOneMegabyteGenuineVideo()
        {
            string trailerPath = Path.Combine(ProjectRootPath, "Logs", "Trailer", "ZENITH_Trailer_v2.mp4");
            Assert.IsTrue(HasValidMp4Signature(trailerPath, out long fileSize),
                $"ZENITH_Trailer_v2.mp4 missing or invalid MP4 signature at '{trailerPath}'.");
            Assert.GreaterOrEqual(fileSize, 1024L * 1024L,
                $"ZENITH_Trailer_v2.mp4 size ({fileSize} bytes) is < 1 MB; expected genuine rendered trailer.");

            yield return null;
        }

        [UnityTest]
        public IEnumerator F13_BVA_RenderTrailerScript_FailsGracefullyOnEmptyMissingFramesDir()
        {
            string scriptPath = Path.Combine(ProjectRootPath, "Tools", "render_trailer_mp4.py");
            Assert.IsTrue(File.Exists(scriptPath));

            string scratchDir = Path.Combine(Application.temporaryCachePath, "zenith-trailer-empty-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(scratchDir);
            string outMp4 = Path.Combine(scratchDir, "should_not_exist.mp4");

            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "python",
                    Arguments = $"\"{scriptPath}\" --frames-dir \"{scratchDir}\" --output \"{outMp4}\"",
                    WorkingDirectory = ProjectRootPath,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };

                using (Process proc = Process.Start(psi))
                {
                    Assert.IsNotNull(proc, "Failed to invoke python for render_trailer_mp4.py.");
                    string stderr = proc.StandardError.ReadToEnd();
                    proc.WaitForExit(15000);
                    Assert.AreNotEqual(0, proc.ExitCode,
                        "render_trailer_mp4.py must exit non-zero when frames directory has zero frames.");
                    Assert.IsFalse(File.Exists(outMp4),
                        "render_trailer_mp4.py must not produce an MP4 when no frames exist.");
                    StringAssert.Contains("No sequential frames", stderr);
                }
            }
            finally
            {
                if (Directory.Exists(scratchDir)) Directory.Delete(scratchDir, true);
            }

            yield return null;
        }

        [UnityTest]
        public IEnumerator F13_BVA_AutoTrailerCaptureTestAttribute_HasTimeoutAndCliGuardAtMethodEntry()
        {
            string scriptPath = Path.Combine(ProjectRootPath, "Assets", "Tests", "PlayMode", "AutoTrailerCapturePlayModeTests.cs");
            Assert.IsTrue(File.Exists(scriptPath));
            string source = File.ReadAllText(scriptPath);

            StringAssert.Contains("[Timeout(", source);
            int methodIdx = source.IndexOf("RecordFullZenithTrailerFramesWhenRequested", StringComparison.Ordinal);
            Assert.Greater(methodIdx, 0);
            string head = source.Substring(methodIdx, Math.Min(350, source.Length - methodIdx));
            StringAssert.Contains("-recordZenithTrailer", head,
                "RecordFullZenithTrailerFramesWhenRequested must guard on -recordZenithTrailer immediately at entry.");

            yield return null;
        }

        // =====================================================================
        // Helpers
        // =====================================================================

        private IEnumerator AssertScenePortalsHaveNoStageLabelsAsync(string sceneName)
        {
            yield return LoadSceneAndWaitAsync(sceneName);
            string[] langs = { "vi", "en" };

            var stagePortals = UnityEngine.Object.FindObjectsByType<StageTransitionPortal>(FindObjectsInactive.Include);
            var bossPortals = UnityEngine.Object.FindObjectsByType<BossArenaPortalInteractable>(FindObjectsInactive.Include);
            Assert.Greater(stagePortals.Length + bossPortals.Length, 0,
                $"Expected at least one portal in scene '{sceneName}'.");

            foreach (string lang in langs)
            {
                SetLanguage(lang);
                yield return null;

                for (int i = 0; i < stagePortals.Length; i++)
                {
                    stagePortals[i].RefreshLabels();
                    Assert.IsFalse(ContainsForbiddenStageOrSpoilerText(stagePortals[i].CurrentTitleDisplay),
                        $"StageTransitionPortal '{stagePortals[i].name}' in '{sceneName}' ({lang}) title has Stage label: '{stagePortals[i].CurrentTitleDisplay}'.");
                    Assert.IsFalse(ContainsForbiddenStageOrSpoilerText(stagePortals[i].CurrentActionDisplay),
                        $"StageTransitionPortal '{stagePortals[i].name}' in '{sceneName}' ({lang}) action has Stage label: '{stagePortals[i].CurrentActionDisplay}'.");
                }

                for (int i = 0; i < bossPortals.Length; i++)
                {
                    bossPortals[i].RefreshLabels();
                    Assert.IsFalse(ContainsForbiddenStageOrSpoilerText(bossPortals[i].CurrentActionDisplay),
                        $"BossArenaPortalInteractable '{bossPortals[i].name}' in '{sceneName}' ({lang}) action has Stage label: '{bossPortals[i].CurrentActionDisplay}'.");
                }
            }
        }

        private static void AssertNoGoldBordersOnImages(GameObject root, string context, bool allowCoinOrTrail)
        {
            var images = root.GetComponentsInChildren<Image>(false);
            for (int i = 0; i < images.Length; i++)
            {
                Image img = images[i];
                if (img == null || !img.enabled || !img.gameObject.activeInHierarchy) continue;
                if (allowCoinOrTrail &&
                    (img.name.IndexOf("Coin", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     img.name.IndexOf("Sun", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     img.name.IndexOf("Trail", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     img.name.IndexOf("Gold", StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    continue;
                }

                if (img.name.IndexOf("Border", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    img.name.IndexOf("Frame", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    img.name.IndexOf("Rim", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    img.name.IndexOf("Divider", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    img.name.IndexOf("Stripe", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    img.name.IndexOf("Line", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    Assert.IsFalse(IsGoldOrOrangeColor(img.color),
                        $"{context}: Image '{img.name}' still has legacy gold/orange color {img.color}.");
                }
            }
        }

        private static void AssertAllTmpClean(GameObject root, string context)
        {
            Canvas.ForceUpdateCanvases();
            var texts = root.GetComponentsInChildren<TMP_Text>(false);
            for (int i = 0; i < texts.Length; i++)
            {
                TMP_Text t = texts[i];
                if (t == null || !t.enabled || !t.gameObject.activeInHierarchy || string.IsNullOrWhiteSpace(t.text)) continue;
                AssertTmpCleanAndNoFallback(t, $"{context} -> {t.name}");
            }
        }
    }
}
