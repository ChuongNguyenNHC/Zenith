using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Zenith.E2E
{
    [TestFixture]
    public sealed class Tier1_UIHudAndLocalizationE2ETests : E2ETestBase
    {
        // =====================================================================
        // Feature 7: Remove Gold/Orange Borders -> Transparent Black + Ink Splash
        // =====================================================================

        [UnityTest]
        public IEnumerator F7_MainMenuAndSettingsPanel_HaveZeroGoldBordersAndUseTransparentBlackInk()
        {
            yield return LoadSceneAndWaitAsync("MainMenu");

            var menu = UnityEngine.Object.FindAnyObjectByType<MainMenuController>();
            Assert.IsNotNull(menu, "MainMenuController missing in MainMenu scene.");

            AssertNoGoldBordersOnHierarchy(menu.gameObject, "MainMenu");

            menu.options.onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.35f);
            Assert.IsNotNull(menu.settings, "MainMenuController.settings is null.");
            Assert.IsTrue(menu.settings.gameObject.activeInHierarchy, "SettingsPanel did not open.");

            for (int tab = 0; tab < 4; tab++)
            {
                menu.settings.ShowTab(tab);
                yield return null;
                Canvas.ForceUpdateCanvases();
                AssertNoGoldBordersOnHierarchy(menu.settings.gameObject, $"SettingsPanel Tab {tab}");
            }

            bool hasTransparentBlack = HasAnyTransparentBlackGraphic(menu.settings.gameObject);
            Assert.IsTrue(hasTransparentBlack, "SettingsPanel must use transparent black Ink & Ember surface.");

            bool hasInkSplash = HasAnyInkSplashGraphic(menu.gameObject);
            Assert.IsTrue(hasInkSplash, "MainMenu/SettingsPanel must include Ink Splash styling.");
        }

        [UnityTest]
        public IEnumerator F7_PauseMenu_HasZeroGoldBordersAndTransparentBlackBackdrop()
        {
            yield return LoadSceneAndWaitAsync("ZenithUnity");

            var pause = PauseMenuController.Instance;
            Assert.IsNotNull(pause, "PauseMenuController.Instance missing in ZenithUnity.");
            pause.Pause();
            yield return new WaitForSecondsRealtime(0.30f);
            Assert.IsTrue(PauseMenuController.IsPaused, "PauseMenu did not enter paused state.");

            AssertNoGoldBordersOnHierarchy(pause.menu, "PauseMenu");
            Assert.IsTrue(HasAnyTransparentBlackGraphic(pause.menu),
                "PauseMenu must use a transparent black backdrop/sheet.");
            Assert.IsTrue(HasAnyInkSplashGraphic(pause.menu),
                "PauseMenu must use Ink Splash visuals.");
        }

        [UnityTest]
        public IEnumerator F7_GameplayHudAndQuestTracker_HaveZeroGoldBorders()
        {
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");

            yield return WaitRealtimeUntil(
                () => ZenithGameplayHUD.Instance != null && ZenithQuestTrackerUI.Instance != null,
                10f,
                "ZenithGameplayHUD or ZenithQuestTrackerUI did not initialize.");

            var hud = ZenithGameplayHUD.Instance;
            var quest = ZenithQuestTrackerUI.Instance;

            AssertNoGoldBordersOnHierarchy(hud.gameObject, "ZenithGameplayHUD", allowGoldCoinName: true);
            AssertNoGoldBordersOnHierarchy(quest.gameObject, "ZenithQuestTrackerUI");

            Assert.IsTrue(HasAnyTransparentBlackGraphic(hud.gameObject),
                "ZenithGameplayHUD vitals/slots must use transparent black backing.");
            Assert.IsTrue(HasAnyTransparentBlackGraphic(quest.gameObject),
                "ZenithQuestTrackerUI must use transparent black card backing.");
        }

        [UnityTest]
        public IEnumerator F7_InventoryPanelAndLootToast_UseTransparentBlackInkSplashAndZeroGoldBorders()
        {
            yield return LoadSceneAndWaitAsync("ZenithUnity");
            PlayerController player = FindPlayer();
            Assert.IsNotNull(player);

            InventoryPanelUI inv = InventoryPanelUI.EnsureInstance();
            Assert.IsNotNull(inv, "InventoryPanelUI failed to instantiate.");

            player.SetInventoryOpen(true);
            yield return new WaitForSecondsRealtime(0.25f);
            Assert.IsTrue(InventoryPanelUI.IsVisible, "InventoryPanelUI did not become visible.");

            for (int tabIdx = 0; tabIdx < 4; tabIdx++)
            {
                inv.SelectTab(tabIdx);
                yield return null;
                Canvas.ForceUpdateCanvases();
                AssertNoGoldBordersOnHierarchy(inv.gameObject, $"InventoryPanelUI Tab {tabIdx}", allowGoldCoinName: true);
            }

            Assert.IsTrue(HasAnyTransparentBlackGraphic(inv.gameObject),
                "InventoryPanelUI must use transparent black panels.");
            Assert.IsTrue(HasAnyInkSplashGraphic(inv.gameObject),
                "InventoryPanelUI must use Ink Splash card/brush artwork.");

            player.SetInventoryOpen(false);
            yield return null;

            LootToastUI toast = LootToastUI.EnsureInstance();
            Assert.IsNotNull(toast);
            PlayerInventoryService.GrantLoot(
                new LootPayload { gold = 120, stoneTier1 = 2, focusTea = 1 },
                "Ink Verification Chest",
                ChestTier.Rare);
            yield return new WaitForSecondsRealtime(0.25f);

            Assert.Greater(toast.ActiveToastCount, 0, "LootToastUI did not display toast card.");
            AssertNoGoldBordersOnHierarchy(toast.gameObject, "LootToastUI", allowGoldCoinName: true);
            Assert.IsTrue(HasAnyTransparentBlackGraphic(toast.gameObject),
                "LootToastUI card must use transparent black Ink & Ember fill.");
        }

        [UnityTest]
        public IEnumerator F7_MasterNpcDialogueUpgradeSkillLearnAndDeathOverlay_HaveZeroGoldBorders()
        {
            yield return LoadSceneAndWaitAsync("ZenithUnity");

            var dialogue = UnityEngine.Object.FindAnyObjectByType<MasterNpcDialogueUI>(FindObjectsInactive.Include);
            Assert.IsNotNull(dialogue, "MasterNpcDialogueUI missing in ZenithUnity.");
            dialogue.OpenDialogue();
            yield return new WaitForSecondsRealtime(0.25f);
            AssertNoGoldBordersOnHierarchy(dialogue.gameObject, "MasterNpcDialogueUI");
            Assert.IsTrue(HasAnyTransparentBlackGraphic(dialogue.gameObject),
                "MasterNpcDialogueUI must use transparent black Ink & Ember surface.");

            var upgrade = UnityEngine.Object.FindAnyObjectByType<AccessoryUpgradeUI>(FindObjectsInactive.Include);
            Assert.IsNotNull(upgrade, "AccessoryUpgradeUI missing in ZenithUnity.");
            upgrade.Open();
            yield return new WaitForSecondsRealtime(0.25f);
            AssertNoGoldBordersOnHierarchy(upgrade.gameObject, "AccessoryUpgradeUI", allowGoldCoinName: true);
            Assert.IsTrue(HasAnyTransparentBlackGraphic(upgrade.gameObject),
                "AccessoryUpgradeUI must use transparent black Ink & Ember surface.");
            upgrade.Close();
            yield return null;

            var skillLearn = UnityEngine.Object.FindAnyObjectByType<MasterSkillLearnUI>(FindObjectsInactive.Include);
            Assert.IsNotNull(skillLearn, "MasterSkillLearnUI missing in ZenithUnity.");
            skillLearn.Open();
            yield return new WaitForSecondsRealtime(0.25f);
            AssertNoGoldBordersOnHierarchy(skillLearn.gameObject, "MasterSkillLearnUI", allowGoldCoinName: true);
            Assert.IsTrue(HasAnyTransparentBlackGraphic(skillLearn.gameObject),
                "MasterSkillLearnUI must use transparent black Ink & Ember surface.");
            skillLearn.Close();
            dialogue.CloseDialogue();
            yield return null;

            PlayerController player = FindPlayer();
            Assert.IsNotNull(player?.Health);
            player.Health.TakeDamage(9999f);
            yield return WaitRealtimeUntil(
                () => PlayerDeathOverlayUI.Instance != null && PlayerDeathOverlayUI.Instance.IsModalVisible,
                5f,
                "PlayerDeathOverlayUI modal did not become visible after lethal damage.");

            AssertNoGoldBordersOnHierarchy(PlayerDeathOverlayUI.Instance.gameObject, "PlayerDeathOverlayUI");
            Assert.IsTrue(HasAnyTransparentBlackGraphic(PlayerDeathOverlayUI.Instance.gameObject),
                "PlayerDeathOverlayUI must use transparent black backdrop.");
        }

        [UnityTest]
        public IEnumerator F7_LavaBossArena_BossHudAndOutcomeOverlay_HaveZeroGoldBordersAtRuntime()
        {
            yield return LoadSceneAndWaitAsync("LavaBossArena");

            var bossHud = UnityEngine.Object.FindAnyObjectByType<BossHUDController>(FindObjectsInactive.Include);
            Assert.IsNotNull(bossHud, "BossHUDController missing in LavaBossArena.");
            Canvas bossCanvas = bossHud.GetComponentInParent<Canvas>();
            Assert.IsNotNull(bossCanvas, "BossHUDController parent Canvas missing.");

            yield return null;
            AssertNoGoldBordersOnHierarchy(bossCanvas.gameObject, "LavaBossArena BossHUDCanvas");

            var outcome = UnityEngine.Object.FindAnyObjectByType<BossOutcomeOverlay>(FindObjectsInactive.Include);
            Assert.IsNotNull(outcome, "BossOutcomeOverlay missing in LavaBossArena.");
            AssertNoGoldBordersOnHierarchy(outcome.gameObject, "BossOutcomeOverlay");
        }

        // =====================================================================
        // Feature 8: White Sliders with Tilted Rectangular Handle
        // =====================================================================

        [UnityTest]
        public IEnumerator F8_SettingsGameplaySliders_SensXAndSensY_UseWhiteTrackFillAndTiltedRectHandle()
        {
            yield return LoadSceneAndWaitAsync("MainMenu");
            var menu = UnityEngine.Object.FindAnyObjectByType<MainMenuController>();
            menu.options.onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.30f);

            menu.settings.ShowTab(0);
            yield return null;

            ZenithSliderControl[] sliders = menu.settings.content.GetComponentsInChildren<ZenithSliderControl>(true);
            Assert.AreEqual(2, sliders.Length, "Gameplay settings tab must expose 2 sliders (sensX, sensY).");

            for (int i = 0; i < sliders.Length; i++)
            {
                bool ok = IsSliderWhiteAndTilted(sliders[i], out string diag);
                Assert.IsTrue(ok, $"Gameplay slider[{i}] failed white+tilted check: {diag}");
            }
        }

        [UnityTest]
        public IEnumerator F8_SettingsAudioSliders_MasterBgmSfx_UseWhiteTrackFillAndTiltedRectHandle()
        {
            yield return LoadSceneAndWaitAsync("MainMenu");
            var menu = UnityEngine.Object.FindAnyObjectByType<MainMenuController>();
            menu.options.onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.30f);

            menu.settings.ShowTab(2);
            yield return null;

            ZenithSliderControl[] sliders = menu.settings.content.GetComponentsInChildren<ZenithSliderControl>(true);
            Assert.AreEqual(3, sliders.Length, "Audio settings tab must expose 3 sliders (master, bgm, sfx).");

            for (int i = 0; i < sliders.Length; i++)
            {
                bool ok = IsSliderWhiteAndTilted(sliders[i], out string diag);
                Assert.IsTrue(ok, $"Audio slider[{i}] failed white+tilted check: {diag}");
            }
        }

        [UnityTest]
        public IEnumerator F8_SettingsVideoHudScaleSlider_UsesWhiteTiltedHandleAndScalesHud()
        {
            yield return LoadSceneAndWaitAsync("ZenithUnity");
            var pause = PauseMenuController.Instance;
            Assert.IsNotNull(pause);

            pause.Pause();
            yield return new WaitForSecondsRealtime(0.30f);
            pause.settingsButton.onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.30f);

            pause.settings.ShowTab(3);
            yield return null;

            ZenithSliderControl[] sliders = pause.settings.content.GetComponentsInChildren<ZenithSliderControl>(true);
            Assert.AreEqual(1, sliders.Length, "Video settings tab must expose 1 slider (hudScale).");

            bool ok = IsSliderWhiteAndTilted(sliders[0], out string diag);
            Assert.IsTrue(ok, $"Video hudScale slider failed white+tilted check: {diag}");

            sliders[0].slider.value = 1.20f;
            yield return null;

            pause.settings.Close();
            yield return new WaitForSecondsRealtime(0.30f);
            pause.Resume();
            yield return null;

            Assert.AreEqual(1.20f, GameSettingsService.Data.hudScale, 0.02f, "hudScale was not updated in GameSettingsService.Data.");
            Assert.IsNotNull(ZenithGameplayHUD.Instance?.VitalsRect);
            Assert.AreEqual(1.20f, ZenithGameplayHUD.Instance.VitalsRect.localScale.x, 0.03f,
                "ZenithGameplayHUD.VitalsRect did not scale to match hudScale slider.");
        }

        [UnityTest]
        public IEnumerator F8_SliderHandlePrefabsAndLiveRect_AreRectangularAndTiltedNotUnrotated()
        {
#if UNITY_EDITOR
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/UI/Prefabs/ZenithSlider.prefab");
            Assert.IsNotNull(prefab, "Assets/UI/Prefabs/ZenithSlider.prefab missing.");
            var prefabCtrl = prefab.GetComponent<ZenithSliderControl>();
            Assert.IsNotNull(prefabCtrl?.slider, "ZenithSlider.prefab missing ZenithSliderControl/Slider.");

            Transform handleTr = prefabCtrl.slider.handleRect != null
                ? prefabCtrl.slider.handleRect
                : prefabCtrl.slider.transform.Find("HandleArea/Handle");
            Assert.IsNotNull(handleTr, "ZenithSlider.prefab missing Handle transform.");

            float prefabAngle = Mathf.DeltaAngle(0f, handleTr.localEulerAngles.z);
            Assert.GreaterOrEqual(Mathf.Abs(prefabAngle), 2f,
                $"ZenithSlider.prefab Handle must be tilted (non-zero Z rotation), got {prefabAngle:0.##} deg.");
#endif

            yield return LoadSceneAndWaitAsync("MainMenu");
            var menu = UnityEngine.Object.FindAnyObjectByType<MainMenuController>();
            menu.options.onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.30f);
            menu.settings.ShowTab(2);
            yield return null;

            ZenithSliderControl[] sliders = menu.settings.content.GetComponentsInChildren<ZenithSliderControl>(true);
            Assert.Greater(sliders.Length, 0);
            foreach (var ctrl in sliders)
            {
                Image handleImg = ctrl.slider.handleRect.GetComponent<Image>();
                Assert.IsNotNull(handleImg);
                float angle = Mathf.DeltaAngle(0f, handleImg.rectTransform.localEulerAngles.z);
                Assert.GreaterOrEqual(Mathf.Abs(angle), 2f,
                    $"Live slider '{ctrl.name}' handle must not be un-tilted 0 deg.");
                Assert.LessOrEqual(Mathf.Abs(angle), 45f,
                    $"Live slider '{ctrl.name}' handle tilt angle {angle:0.##} deg exceeds sleek tilt bounds.");
            }
        }

        [UnityTest]
        public IEnumerator F8_SliderInteractiveValueChange_UpdatesSettingsDataAndNonGoldValueTmp()
        {
            yield return LoadSceneAndWaitAsync("MainMenu");
            var menu = UnityEngine.Object.FindAnyObjectByType<MainMenuController>();
            menu.options.onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.30f);

            menu.settings.ShowTab(2);
            yield return null;

            ZenithSliderControl[] sliders = menu.settings.content.GetComponentsInChildren<ZenithSliderControl>(true);
            Assert.GreaterOrEqual(sliders.Length, 1);
            ZenithSliderControl master = sliders[0];

            master.slider.value = 0.42f;
            yield return null;

            Assert.AreEqual(0.42f, GameSettingsService.Data.masterVolume, 0.02f,
                "Interactive slider change did not update GameSettingsService.Data.masterVolume.");
            Assert.IsNotNull(master.value, "ZenithSliderControl.value TMP_Text is null.");
            StringAssert.Contains("42", master.value.text,
                "ZenithSliderControl.value text did not update to reflect 42%.");
            Assert.IsFalse(IsGoldOrOrangeColor(master.value.color),
                $"ZenithSliderControl.value text still uses gold/orange color {master.value.color}.");
            AssertTmpCleanAndNoFallback(master.value, "Slider value text");
        }

        // =====================================================================
        // Feature 9: Equipped Skill Bar (Q F G H Z X C V) + Cooldown Sweep & Timer
        // =====================================================================

        [UnityTest]
        public IEnumerator F9_WithZeroSkillsEquipped_HudRendersZeroSkillSlots()
        {
            yield return LoadSceneAndWaitAsync("ZenithUnity");
            PlayerController player = FindPlayer();
            Assert.IsNotNull(player);

            PlayerSkillService.ResetToDefaults(true);
            player.SyncSkillSlotsFromService();
            yield return null;
            yield return null;

            List<GameObject> slots = FindHudSkillSlotObjects();
            Assert.AreEqual(0, slots.Count, "HUD must render 0 skill slots when no skills are equipped.");
            Assert.AreEqual(0, ZenithGameplayHUD.Instance.ActiveSkillSlotCount,
                "ZenithGameplayHUD.ActiveSkillSlotCount must be 0 when unequipped.");
        }

        [UnityTest]
        public IEnumerator F9_WithThreeEquippedSkills_HudRendersMatchingSlotsAndPreservesVitalsLayout()
        {
            yield return LoadSceneAndWaitAsync("ZenithUnity");
            PlayerController player = FindPlayer();
            Assert.IsNotNull(player);

            PlayerSkillService.ResetToDefaults(true);
            PlayerSkillService.GrantSkillForTests("five_inch_punch", 0); // Q
            PlayerSkillService.GrantSkillForTests("charge_fist", 2);     // G
            PlayerSkillService.GrantSkillForTests("super_blast", 5);     // X
            player.SyncSkillSlotsFromService();
            yield return null;
            yield return null;

            List<GameObject> slots = FindHudSkillSlotObjects();
            Assert.AreEqual(3, slots.Count, "HUD must render exactly 3 visible skill slots for 3 equipped skills.");
            Assert.AreEqual(3, ZenithGameplayHUD.Instance.ActiveSkillSlotCount);

            string[] expectedKeycaps = { "Q", "G", "X" };
            for (int i = 0; i < slots.Count; i++)
            {
                Assert.IsTrue(TryFindSkillCooldownVisuals(slots[i], out _, out _, out TMP_Text keycap),
                    $"Slot {i} missing cooldown/keycap visuals.");
                Assert.IsNotNull(keycap, $"Slot {i} missing keycap TMP_Text.");
                Assert.AreEqual(expectedKeycaps[i], keycap.text.Trim().ToUpperInvariant(),
                    $"Slot {i} keycap mismatch.");
            }

            Rect vitalsRect = GetWorldRect(ZenithGameplayHUD.Instance.VitalsRect);
            Rect quickRect = GetWorldRect(ZenithGameplayHUD.Instance.QuickItemsRect);
            for (int i = 0; i < slots.Count; i++)
            {
                Rect slotRect = GetWorldRect((RectTransform)slots[i].transform);
                Assert.IsFalse(vitalsRect.Overlaps(slotRect),
                    $"Skill slot {i} overlaps BottomLeftVitals.");
                Assert.IsFalse(quickRect.Overlaps(slotRect),
                    $"Skill slot {i} overlaps BottomRightQuickItems.");
            }
        }

        [UnityTest]
        public IEnumerator F9_ActivatingEquippedSkill_TriggersDarkCooldownSweepAndSecondsText()
        {
            yield return LoadSceneAndWaitAsync("ZenithUnity");
            PlayerController player = FindPlayer();
            Assert.IsNotNull(player);

            PlayerSkillService.ResetToDefaults(true);
            PlayerSkillService.GrantSkillForTests("five_inch_punch", 0);
            player.SyncSkillSlotsFromService();
            yield return null;

            bool used = player.UseSkill(0);
            Assert.IsTrue(used, "PlayerController.UseSkill(0) failed for equipped five_inch_punch.");
            yield return null;

            List<GameObject> slots = FindHudSkillSlotObjects();
            Assert.AreEqual(1, slots.Count);
            Assert.IsTrue(TryFindSkillCooldownVisuals(slots[0], out Image sweep, out TMP_Text secText, out _));
            Assert.IsNotNull(sweep, "Skill slot missing cooldown sweep Image.");
            Assert.Greater(sweep.fillAmount, 0.5f, "Cooldown sweep fillAmount should start near 1.0 after skill cast.");
            Assert.Less(sweep.color.r, 0.25f, "Cooldown sweep must be a dark overlay.");
            Assert.Greater(sweep.color.a, 0.35f, "Cooldown sweep must be clearly visible.");

            Assert.IsNotNull(secText, "Skill slot missing cooldown seconds TMP_Text.");
            Assert.IsTrue(secText.gameObject.activeInHierarchy, "Cooldown seconds text must be active during cooldown.");
            Assert.IsTrue(float.TryParse(secText.text.Trim().TrimEnd('s', 'S'),
                System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture,
                out float displayedSec) && displayedSec > 0f,
                $"Expected positive cooldown seconds readout, got '{secText.text}'.");
        }

        [UnityTest]
        public IEnumerator F9_SkillCooldownSweepAndSeconds_DecreaseSmoothlyMatchingPlayerController()
        {
            yield return LoadSceneAndWaitAsync("ZenithUnity");
            PlayerController player = FindPlayer();
            Assert.IsNotNull(player);

            PlayerSkillService.ResetToDefaults(true);
            PlayerSkillService.GrantSkillForTests("five_inch_punch", 0);
            player.SyncSkillSlotsFromService();
            yield return null;

            Assert.IsTrue(player.UseSkill(0));
            yield return null;

            List<GameObject> slots = FindHudSkillSlotObjects();
            Assert.AreEqual(1, slots.Count);
            Assert.IsTrue(TryFindSkillCooldownVisuals(slots[0], out Image sweep, out TMP_Text secText, out _));

            float fillBefore = sweep.fillAmount;
            float cdBefore = player.GetSkillSlot(0).CooldownRemaining;

            yield return new WaitForSecondsRealtime(0.8f);

            float fillAfter = sweep.fillAmount;
            float cdAfter = player.GetSkillSlot(0).CooldownRemaining;
            float totalCd = Mathf.Max(0.01f, player.GetSkillSlot(0).Cooldown);

            Assert.Less(cdAfter, cdBefore, "PlayerController skill cooldown did not tick down.");
            Assert.Less(fillAfter, fillBefore, "HUD cooldown sweep fillAmount did not decrease over time.");
            Assert.AreEqual(cdAfter / totalCd, fillAfter, 0.12f,
                "HUD cooldown sweep fillAmount must track CooldownRemaining / Cooldown.");
            Assert.IsTrue(secText.gameObject.activeInHierarchy);
        }

        [UnityTest]
        public IEnumerator F9_RebindingSkill1_UpdatesHudSkillSlotKeycapDynamically()
        {
            yield return LoadSceneAndWaitAsync("ZenithUnity");
            PlayerController player = FindPlayer();
            Assert.IsNotNull(player);

            PlayerSkillService.ResetToDefaults(true);
            PlayerSkillService.GrantSkillForTests("five_inch_punch", 0);
            player.SyncSkillSlotsFromService();
            yield return null;

            List<GameObject> slots = FindHudSkillSlotObjects();
            Assert.AreEqual(1, slots.Count);
            Assert.IsTrue(TryFindSkillCooldownVisuals(slots[0], out _, out _, out TMP_Text keycap));
            Assert.AreEqual("Q", keycap.text.Trim().ToUpperInvariant());

            var binding = KeybindRebindService.Bindings().First(row => row.action.name == "Skill1");
            bool? accepted = null;
            Keyboard kb = InputSystem.AddDevice<Keyboard>();
            try
            {
                kb.MakeCurrent();
                KeybindRebindService.Begin(binding.action, binding.index, ok => accepted = ok);
                InputSystem.QueueStateEvent(kb, new KeyboardState(Key.T));
                InputSystem.Update();
                yield return new WaitForSecondsRealtime(0.25f);
                InputSystem.QueueStateEvent(kb, new KeyboardState());
                InputSystem.Update();
            }
            finally
            {
                KeybindRebindService.Cancel();
                if (kb != null && kb.added) InputSystem.RemoveDevice(kb);
            }

            Assert.AreEqual(true, accepted, "Skill1 rebind to Key.T was not accepted.");
            yield return null;
            yield return null;

            string expectedLabel = KeybindRebindService.GetDisplayLabel("Skill1", "Q").ToUpperInvariant();
            Assert.AreEqual("T", expectedLabel);
            Assert.AreEqual(expectedLabel, keycap.text.Trim().ToUpperInvariant(),
                "HUD skill slot keycap did not dynamically update after KeybindRebindService rebind.");
        }

        [UnityTest]
        public IEnumerator F9_FocusTeaConsumable_ResetsSkillCooldownSweepAndSecondsToReady()
        {
            yield return LoadSceneAndWaitAsync("ZenithUnity");
            PlayerController player = FindPlayer();
            Assert.IsNotNull(player);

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

            bool usedTea = player.UseItem(1); // Focus Tea resets all skill cooldowns
            Assert.IsTrue(usedTea, "Focus Tea (slot 1) failed to activate.");
            yield return null;
            yield return null;

            Assert.AreEqual(0f, player.GetSkillSlot(0).CooldownRemaining, 0.001f);
            Assert.LessOrEqual(sweep.fillAmount, 0.01f,
                "Focus Tea must reset HUD skill cooldown sweep fillAmount to 0.");
            bool textCleared = !secText.gameObject.activeInHierarchy || string.IsNullOrWhiteSpace(secText.text);
            Assert.IsTrue(textCleared, $"Cooldown seconds text must clear after Focus Tea, got '{secText.text}'.");
        }

        // =====================================================================
        // Feature 10: VI/EN Localization & Font Audit
        // =====================================================================

        [UnityTest]
        public IEnumerator F10_MainMenuAndSettingsPanel_AllTmpCleanAndNoLiberationSansInViAndEn()
        {
            yield return LoadSceneAndWaitAsync("MainMenu");
            var menu = UnityEngine.Object.FindAnyObjectByType<MainMenuController>();
            Assert.IsNotNull(menu);

            string[] langs = { "vi", "en" };
            foreach (string lang in langs)
            {
                SetLanguage(lang);
                yield return null;
                AssertAllActiveTmpInRootClean(menu.gameObject, $"MainMenu ({lang})");

                menu.options.onClick.Invoke();
                yield return new WaitForSecondsRealtime(0.30f);
                for (int t = 0; t < 4; t++)
                {
                    menu.settings.ShowTab(t);
                    yield return null;
                    AssertAllActiveTmpInRootClean(menu.settings.gameObject, $"SettingsPanel Tab {t} ({lang})");
                }
                menu.settings.Close();
                yield return new WaitForSecondsRealtime(0.30f);
            }
        }

        [UnityTest]
        public IEnumerator F10_PauseMenuGameplayHudAndQuestTracker_AllTmpCleanInViAndEn()
        {
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");
            yield return WaitRealtimeUntil(
                () => ZenithGameplayHUD.Instance != null && ZenithQuestTrackerUI.Instance != null,
                10f);

            PlayerSkillService.GrantSkillForTests("five_inch_punch", 0);
            FindPlayer().SyncSkillSlotsFromService();

            string[] langs = { "vi", "en" };
            foreach (string lang in langs)
            {
                SetLanguage(lang);
                yield return null;
                AssertAllActiveTmpInRootClean(ZenithGameplayHUD.Instance.gameObject, $"GameplayHUD ({lang})");
                AssertAllActiveTmpInRootClean(ZenithQuestTrackerUI.Instance.gameObject, $"QuestTracker ({lang})");

                PauseMenuController.Instance.Pause();
                yield return new WaitForSecondsRealtime(0.28f);
                AssertAllActiveTmpInRootClean(PauseMenuController.Instance.menu, $"PauseMenu ({lang})");
                PauseMenuController.Instance.Resume();
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator F10_InventoryDeathOverlayAndZoneBanner_AllTmpCleanInViAndEn()
        {
            yield return LoadSceneAndWaitAsync("ZenithUnity");
            PlayerController player = FindPlayer();
            Assert.IsNotNull(player);

            InventoryPanelUI inv = InventoryPanelUI.EnsureInstance();
            string[] langs = { "vi", "en" };
            foreach (string lang in langs)
            {
                SetLanguage(lang);
                yield return null;

                player.SetInventoryOpen(true);
                yield return new WaitForSecondsRealtime(0.22f);
                for (int tab = 0; tab < 4; tab++)
                {
                    inv.SelectTab(tab);
                    yield return null;
                    AssertAllActiveTmpInRootClean(inv.gameObject, $"Inventory Tab {tab} ({lang})");
                }
                player.SetInventoryOpen(false);
                yield return null;

                ZoneTitleBannerUI.ShowToast(
                    LocalizationService.Get("zoneDojoTitle"),
                    LocalizationService.Get("zoneDojoSub"));
                yield return new WaitForSecondsRealtime(0.25f);
                Assert.IsNotNull(ZoneTitleBannerUI.Instance);
                AssertAllActiveTmpInRootClean(ZoneTitleBannerUI.Instance.gameObject, $"ZoneTitleBannerUI ({lang})");
            }

            player.Health.TakeDamage(9999f);
            yield return WaitRealtimeUntil(
                () => PlayerDeathOverlayUI.Instance != null && PlayerDeathOverlayUI.Instance.IsModalVisible,
                5f);

            foreach (string lang in langs)
            {
                SetLanguage(lang);
                yield return null;
                AssertAllActiveTmpInRootClean(PlayerDeathOverlayUI.Instance.gameObject, $"PlayerDeathOverlayUI ({lang})");
            }
        }

        [UnityTest]
        public IEnumerator F10_MasterNpcDialogueUpgradeAndSkillLearn_AllTmpCleanInViAndEn()
        {
            yield return LoadSceneAndWaitAsync("ZenithUnity");

            var dialogue = UnityEngine.Object.FindAnyObjectByType<MasterNpcDialogueUI>(FindObjectsInactive.Include);
            var upgrade = UnityEngine.Object.FindAnyObjectByType<AccessoryUpgradeUI>(FindObjectsInactive.Include);
            var skillLearn = UnityEngine.Object.FindAnyObjectByType<MasterSkillLearnUI>(FindObjectsInactive.Include);
            Assert.IsNotNull(dialogue);
            Assert.IsNotNull(upgrade);
            Assert.IsNotNull(skillLearn);

            string[] langs = { "vi", "en" };
            foreach (string lang in langs)
            {
                SetLanguage(lang);
                yield return null;

                dialogue.OpenDialogue();
                yield return new WaitForSecondsRealtime(0.22f);
                AssertAllActiveTmpInRootClean(dialogue.gameObject, $"MasterNpcDialogueUI ({lang})");

                upgrade.Open();
                yield return new WaitForSecondsRealtime(0.22f);
                AssertAllActiveTmpInRootClean(upgrade.gameObject, $"AccessoryUpgradeUI ({lang})");
                upgrade.Close();
                yield return null;

                skillLearn.Open();
                yield return new WaitForSecondsRealtime(0.22f);
                AssertAllActiveTmpInRootClean(skillLearn.gameObject, $"MasterSkillLearnUI ({lang})");
                skillLearn.Close();
                dialogue.CloseDialogue();
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator F10_LiveLanguageSwitchingViEnVi_UpdatesLocalizedTextsWithoutClippingOrDiacriticLoss()
        {
            yield return LoadSceneAndWaitAsync("MainMenu");
            var menu = UnityEngine.Object.FindAnyObjectByType<MainMenuController>();
            Assert.IsNotNull(menu);

            SetLanguage("vi");
            yield return null;
            string viPlay = menu.play.GetComponentInChildren<TMP_Text>().text;
            Assert.IsFalse(viPlay.Contains("?"), $"Vietnamese text contains replacement char: '{viPlay}'.");
            Assert.AreEqual("BẮT ĐẦU", viPlay.Trim().ToUpperInvariant());

            menu.options.onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.28f);
            string viBack = menu.settings.back.GetComponentInChildren<TMP_Text>().text;

            SetLanguage("en");
            yield return null;
            string enPlay = menu.play.GetComponentInChildren<TMP_Text>().text;
            string enBack = menu.settings.back.GetComponentInChildren<TMP_Text>().text;
            Assert.AreNotEqual(viPlay, enPlay, "MainMenu Play label did not update from VI to EN.");
            Assert.AreEqual("BACK", enBack.Trim().ToUpperInvariant());
            AssertAllActiveTmpInRootClean(menu.settings.gameObject, "LiveSwitch EN Settings");

            SetLanguage("vi");
            yield return null;
            string restoredViPlay = menu.play.GetComponentInChildren<TMP_Text>().text;
            string restoredViBack = menu.settings.back.GetComponentInChildren<TMP_Text>().text;
            Assert.AreEqual(viPlay, restoredViPlay, "Play label did not restore cleanly back to VI.");
            Assert.AreEqual(viBack, restoredViBack, "Back label did not restore cleanly back to VI.");
            AssertAllActiveTmpInRootClean(menu.settings.gameObject, "LiveSwitch VI Settings");
        }

        // =====================================================================
        // Shared Private Assertion Helpers
        // =====================================================================

        private static void AssertNoGoldBordersOnHierarchy(
            GameObject root,
            string context,
            bool allowGoldCoinName = false)
        {
            Assert.IsNotNull(root, $"{context}: root is null.");
            var images = root.GetComponentsInChildren<Image>(false);
            for (int i = 0; i < images.Length; i++)
            {
                Image img = images[i];
                if (img == null || !img.enabled || !img.gameObject.activeInHierarchy) continue;

                string n = img.gameObject.name;
                if (allowGoldCoinName &&
                    (n.IndexOf("Coin", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     n.IndexOf("Sun", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     n.IndexOf("Trail", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     n.IndexOf("Ember", StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    continue;
                }

                if (IsBorderOrFrameGraphic(n))
                {
                    Assert.IsFalse(IsGoldOrOrangeColor(img.color),
                        $"{context}: Image '{GetHierarchyPath(img.transform)}' still uses legacy gold/orange border color {img.color}.");
                }
            }
        }

        private static bool IsBorderOrFrameGraphic(string goName)
        {
            if (string.IsNullOrEmpty(goName)) return false;
            return goName.IndexOf("Border", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   goName.IndexOf("Frame", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   goName.IndexOf("Divider", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   goName.IndexOf("Rule", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   goName.IndexOf("Backing", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   goName.IndexOf("Rim", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   goName.IndexOf("Seal", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   goName.IndexOf("QuickItem", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   goName.IndexOf("RelicSocket", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   goName.IndexOf("Pill", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   goName.IndexOf("QuestCard", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   goName.IndexOf("Underline", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   goName.IndexOf("Selected", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool HasAnyTransparentBlackGraphic(GameObject root)
        {
            var images = root.GetComponentsInChildren<Image>(false);
            for (int i = 0; i < images.Length; i++)
            {
                Image img = images[i];
                if (img != null && img.enabled && img.gameObject.activeInHierarchy && IsTransparentBlackColor(img.color))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool HasAnyInkSplashGraphic(GameObject root)
        {
            var graphics = root.GetComponentsInChildren<Graphic>(false);
            for (int i = 0; i < graphics.Length; i++)
            {
                Graphic g = graphics[i];
                if (g != null && g.enabled && g.gameObject.activeInHierarchy && HasInkSplashVisual(g))
                {
                    return true;
                }
            }
            return false;
        }

        private static void AssertAllActiveTmpInRootClean(GameObject root, string context)
        {
            Assert.IsNotNull(root, $"{context}: root is null.");
            Canvas.ForceUpdateCanvases();
            var texts = root.GetComponentsInChildren<TMP_Text>(false);
            for (int i = 0; i < texts.Length; i++)
            {
                TMP_Text t = texts[i];
                if (t == null || !t.enabled || !t.gameObject.activeInHierarchy) continue;
                if (string.IsNullOrWhiteSpace(t.text)) continue;
                AssertTmpCleanAndNoFallback(t, $"{context} -> {GetHierarchyPath(t.transform)}");
            }
        }

        private static string GetHierarchyPath(Transform tr)
        {
            if (tr == null) return "<null>";
            var parts = new List<string>();
            Transform cur = tr;
            while (cur != null)
            {
                parts.Add(cur.name);
                cur = cur.parent;
            }
            parts.Reverse();
            return string.Join("/", parts);
        }
    }
}
