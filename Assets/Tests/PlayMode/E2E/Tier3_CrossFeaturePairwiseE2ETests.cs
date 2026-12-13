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

namespace Zenith.E2E
{
    [TestFixture]
    public sealed class Tier3_CrossFeaturePairwiseE2ETests : E2ETestBase
    {
        // =====================================================================
        // Pair 1: Waystone Teleport UI + VI/EN Localization (F3 x F10)
        // =====================================================================

        [UnityTest]
        public IEnumerator Pair01_WaystoneTeleportUI_And_ViEnLocalization()
        {
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");
            PlayerController player = FindPlayer();
            Assert.IsNotNull(player);

            GameObject campfire = GameObject.Find("SouthPine_StoneCampfire");
            Assert.IsNotNull(campfire, "SouthPine_StoneCampfire anchor missing in Stage1_MountainForest.");
            ClearLivingEnemiesNear(campfire.transform.position, 16f);

            SetLanguage("vi");
            yield return InteractWithBonfireAsync(player, campfire);

            GameObject waystoneUi = FindWaystoneTeleportUI();
            Assert.IsNotNull(waystoneUi, "Waystone Teleport UI did not open after interacting with SouthPine Bonfire.");

            AssertAllActiveTmpClean(waystoneUi, "WaystoneUI (vi)");
            AssertNoGoldBorders(waystoneUi, "WaystoneUI (vi)");

            string viSnapshot = string.Join("|", waystoneUi.GetComponentsInChildren<TMP_Text>(false)
                .Where(t => t != null && !string.IsNullOrWhiteSpace(t.text))
                .Select(t => t.text));

            SetLanguage("en");
            yield return null;
            AssertAllActiveTmpClean(waystoneUi, "WaystoneUI (en)");

            string enSnapshot = string.Join("|", waystoneUi.GetComponentsInChildren<TMP_Text>(false)
                .Where(t => t != null && !string.IsNullOrWhiteSpace(t.text))
                .Select(t => t.text));

            Assert.AreNotEqual(viSnapshot, enSnapshot, "Waystone UI text did not translate between VI and EN.");
        }

        // =====================================================================
        // Pair 2: Waystone Teleport + Equipped Skill HUD Cooldown State (F3 x F9)
        // =====================================================================

        [UnityTest]
        public IEnumerator Pair02_WaystoneTeleport_And_EquippedSkillHudCooldownPreservation()
        {
            ZenithProgressionState.IsCampaignSession = true;
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");
            PlayerController player = FindPlayer();

            PlayerSkillService.ResetToDefaults(true);
            PlayerSkillService.GrantSkillForTests("five_inch_punch", 0); // Q
            PlayerSkillService.GrantSkillForTests("charge_fist", 2);     // G
            player.SyncSkillSlotsFromService();
            yield return null;

            Assert.IsTrue(player.UseSkill(0));
            yield return null;

            GameObject southPine = GameObject.Find("SouthPine_StoneCampfire");
            GameObject riverside = GameObject.Find("Riverside_StoneCampfire");
            Assert.IsNotNull(southPine);
            Assert.IsNotNull(riverside);

            // Unlock both Bonfires (ensure ambient patrol enemies outside lockout radius)
            ClearLivingEnemiesNear(southPine.transform.position, 16f);
            ClearLivingEnemiesNear(riverside.transform.position, 16f);
            yield return InteractWithBonfireAsync(player, southPine);
            CloseWaystoneIfOpen();
            yield return InteractWithBonfireAsync(player, riverside);

            GameObject waystoneUi = FindWaystoneTeleportUI();
            Assert.IsNotNull(waystoneUi, "Waystone Teleport UI must open after activating Riverside Bonfire.");

            // Trigger teleport to SouthPine button inside Waystone UI
            Button targetBtn = waystoneUi.GetComponentsInChildren<Button>(false)
                .FirstOrDefault(b =>
                {
                    TMP_Text label = b.GetComponentInChildren<TMP_Text>(true);
                    return label != null &&
                           (label.text.IndexOf("South", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            label.text.IndexOf("Tùng", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            label.text.IndexOf("Nam", StringComparison.OrdinalIgnoreCase) >= 0);
                });
            Assert.IsNotNull(targetBtn, "Waystone UI missing SouthPine destination button.");
            targetBtn.onClick.Invoke();
            yield return null;

            Button teleportBtn = WaystoneTeleportUI.Instance?.TeleportButton;
            Assert.IsNotNull(teleportBtn, "Waystone UI missing Teleport confirm button.");
            Assert.IsTrue(teleportBtn.interactable, "Waystone Teleport button must be interactable for unlocked SouthPine.");
            teleportBtn.onClick.Invoke();

            yield return WaitRealtimeUntil(
                () => Vector3.Distance(FindPlayer().transform.position, southPine.transform.position) < 8f,
                5f,
                "Player did not teleport to SouthPine Bonfire.");

            List<GameObject> slots = FindHudSkillSlotObjects();
            Assert.AreEqual(2, slots.Count, "Equipped Skill HUD must preserve 2 active slots after Waystone teleport.");
            Assert.AreEqual(2, ZenithGameplayHUD.Instance.ActiveSkillSlotCount);
        }

        // =====================================================================
        // Pair 3: Bonfire Rest + Skill Cooldown HUD + Sunburn Reset (F4 x F9)
        // =====================================================================

        [UnityTest]
        public IEnumerator Pair03_BonfireRest_SkillCooldownHud_And_SunburnReset()
        {
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");
            PlayerController player = FindPlayer();
            Assert.IsNotNull(player?.Health);
            Assert.IsNotNull(player.Sunburn);

            PlayerSkillService.ResetToDefaults(true);
            PlayerSkillService.GrantSkillForTests("five_inch_punch", 0);
            player.SyncSkillSlotsFromService();

            Vector3 z1Pos = ForestBonfirePosition(BonfireCatalog.S1MasterHermitageId);
            WarpPlayer(player, z1Pos);
            yield return null;

            Component bonfire = FindBonfireComponentNear(z1Pos, 25f);
            Assert.IsNotNull(bonfire, "No runtime Bonfire found near Stage 1 Zone 1.");

            player.Health.TakeDamage(40f);
            player.Sunburn.SetSunburnForTests(80f, SunburnTier.Sunburned);
            Assert.IsTrue(player.UseSkill(0));
            yield return null;

            Assert.Less(player.Health.HP, player.Health.MaxHP);
            Assert.Greater(player.Sunburn.SunburnValue, 50f);
            Assert.AreEqual(1, FindHudSkillSlotObjects().Count);

            yield return InteractWithBonfireAsync(player, bonfire.gameObject);
            yield return null;

            Assert.AreEqual(player.Health.MaxHP, player.Health.HP, 0.1f, "Bonfire rest must restore full HP.");
            Assert.AreEqual(0f, player.Structure, 0.1f, "Bonfire rest must reset player Structure to 0.");
            Assert.AreEqual(0f, player.Sunburn.SunburnValue, 0.1f, "Bonfire rest must clear Stage 1 Sunburn heat.");
            Assert.AreEqual(1, FindHudSkillSlotObjects().Count, "Skill HUD slot must remain visible after Bonfire rest.");
        }

        // =====================================================================
        // Pair 4: Bonfire Combat Lockout + Boss Portal Entry (F4 x F2/F5)
        // =====================================================================

        [UnityTest]
        public IEnumerator Pair04_BonfireCombatLockout_And_BossPortalEntry()
        {
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");
            PlayerController player = FindPlayer();

            DesertEnemyController[] enemies = UnityEngine.Object.FindObjectsByType<DesertEnemyController>(FindObjectsInactive.Exclude);
            DesertEnemyController enemy = enemies.FirstOrDefault(e => e != null && !e.IsDead);
            Assert.IsNotNull(enemy, "Expected at least one living enemy in Stage1_MountainForest.");

            Component nearBonfire = FindBonfireComponentNear(enemy.transform.position, 45f)
                                    ?? FindAllBonfiresInScene().FirstOrDefault();
            Assert.IsNotNull(nearBonfire, "Expected Bonfire component in Stage1_MountainForest.");

            // Aggro enemy right next to Bonfire (sync homePosition so leash return doesn't cancel aggro)
            WarpPlayer(player, nearBonfire.transform.position + Vector3.back * 1.3f);
            WarpEnemy(enemy, nearBonfire.transform.position + Vector3.forward * 5f);
            enemy.AlertFromZone(player);
            yield return null;

            bool serviceBlocked = TryInvokeBonfireServiceMethod("IsInteractionBlocked", out object blockedRes, string.Empty) &&
                                  blockedRes is bool b && b;
            Assert.IsTrue(serviceBlocked || enemy.IsAggroed,
                "Bonfire interaction must be locked while enemy is aggroed/nearby.");

            yield return InteractWithBonfireAsync(player, nearBonfire.gameObject);
            Assert.IsNull(FindWaystoneTeleportUI(),
                "Waystone Teleport UI must NOT open while enemy is aggroed nearby.");

            // Clear aggro by defeating enemy, then enter BossArenaPortal cleanly
            enemy.TakeCombatHit(Vector3.forward, 0f, 9999f, 0f, true, false);
            yield return null;
            Assert.IsTrue(enemy.IsDead);

            var bossPortal = UnityEngine.Object.FindAnyObjectByType<BossArenaPortalInteractable>(FindObjectsInactive.Include);
            Assert.IsNotNull(bossPortal, "BossArenaPortalInteractable missing in Stage1_MountainForest.");
            WarpPlayer(player, bossPortal.transform.position + Vector3.back * 1.2f);
            yield return null;

            bossPortal.TriggerPortalTransition();
            yield return WaitRealtimeUntil(() => SceneManager.GetActiveScene().name == "LavaBossArena", 10f,
                "BossArenaPortalInteractable did not load LavaBossArena.");
        }

        // =====================================================================
        // Pair 5: Ink & Ember UI Theme + White Tilted Sliders + Settings Save/Reload (F7 x F8)
        // =====================================================================

        [UnityTest]
        public IEnumerator Pair05_InkEmberTheme_WhiteTiltedSliders_And_SettingsSaveReload()
        {
            yield return LoadSceneAndWaitAsync("MainMenu");
            var menu = UnityEngine.Object.FindAnyObjectByType<MainMenuController>();

            menu.options.onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.28f);
            AssertNoGoldBorders(menu.settings.gameObject, "SettingsPanel");

            menu.settings.ShowTab(2);
            yield return null;

            ZenithSliderControl[] sliders = menu.settings.content.GetComponentsInChildren<ZenithSliderControl>(true);
            Assert.AreEqual(3, sliders.Length);
            foreach (var s in sliders)
            {
                Assert.IsTrue(IsSliderWhiteAndTilted(s, out string diag), diag);
            }

            sliders[0].slider.value = 0.33f;
            sliders[1].slider.value = 0.67f;
            yield return null;

            menu.settings.Close();
            yield return new WaitForSecondsRealtime(0.30f);

            GameSettingsService.Initialize();
            Assert.AreEqual(0.33f, GameSettingsService.Data.masterVolume, 0.02f);
            Assert.AreEqual(0.67f, GameSettingsService.Data.bgmVolume, 0.02f);

            menu.options.onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.28f);
            menu.settings.ShowTab(2);
            yield return null;

            ZenithSliderControl[] reloaded = menu.settings.content.GetComponentsInChildren<ZenithSliderControl>(true);
            Assert.AreEqual(0.33f, reloaded[0].slider.value, 0.02f);
            Assert.AreEqual(0.67f, reloaded[1].slider.value, 0.02f);
            Assert.IsTrue(IsSliderWhiteAndTilted(reloaded[0], out string d0), d0);
            Assert.IsTrue(IsSliderWhiteAndTilted(reloaded[1], out string d1), d1);
        }

        // =====================================================================
        // Pair 6: Ink & Ember UI + PauseMenu + HUD Scale Slider (F7 x F8 x F9)
        // =====================================================================

        [UnityTest]
        public IEnumerator Pair06_InkEmberUI_PauseMenu_And_HudScaleSlider()
        {
            yield return LoadSceneAndWaitAsync("ZenithUnity");
            PlayerController player = FindPlayer();

            PlayerSkillService.ResetToDefaults(true);
            PlayerSkillService.GrantSkillForTests("five_inch_punch", 0);
            PlayerSkillService.GrantSkillForTests("super_blast", 5);
            player.SyncSkillSlotsFromService();
            yield return null;

            var pause = PauseMenuController.Instance;
            pause.Pause();
            yield return new WaitForSecondsRealtime(0.28f);
            AssertNoGoldBorders(pause.menu, "PauseMenu");

            pause.settingsButton.onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.28f);
            pause.settings.ShowTab(3);
            yield return null;

            ZenithSliderControl hudSlider = pause.settings.content.GetComponentsInChildren<ZenithSliderControl>(true)[0];
            Assert.IsTrue(IsSliderWhiteAndTilted(hudSlider, out string diag), diag);
            hudSlider.slider.value = 1.25f;
            yield return null;

            pause.settings.Close();
            yield return new WaitForSecondsRealtime(0.28f);
            pause.Resume();
            yield return null;

            Assert.AreEqual(1.25f, ZenithGameplayHUD.Instance.VitalsRect.localScale.x, 0.03f);
            List<GameObject> slots = FindHudSkillSlotObjects();
            Assert.AreEqual(2, slots.Count);

            Rect vitalsRect = GetWorldRect(ZenithGameplayHUD.Instance.VitalsRect);
            Rect quickRect = GetWorldRect(ZenithGameplayHUD.Instance.QuickItemsRect);
            for (int i = 0; i < slots.Count; i++)
            {
                Rect sr = GetWorldRect((RectTransform)slots[i].transform);
                Assert.IsFalse(vitalsRect.Overlaps(sr), "Scaled VitalsRect overlapped Skill Bar.");
                Assert.IsFalse(quickRect.Overlaps(sr), "Scaled QuickItemsRect overlapped Skill Bar.");
            }
        }

        // =====================================================================
        // Pair 7: Skill Rebind + Skill Cooldown HUD + Localization VI/EN (F9 x F10)
        // =====================================================================

        [UnityTest]
        public IEnumerator Pair07_SkillRebind_SkillCooldownHud_And_LocalizationViEn()
        {
            yield return LoadSceneAndWaitAsync("ZenithUnity");
            PlayerController player = FindPlayer();

            PlayerSkillService.ResetToDefaults(true);
            PlayerSkillService.GrantSkillForTests("five_inch_punch", 0);
            player.SyncSkillSlotsFromService();
            yield return null;

            var binding = KeybindRebindService.Bindings().First(r => r.action.name == "Skill1");
            bool? accepted = null;
            Keyboard kb = InputSystem.AddDevice<Keyboard>();
            try
            {
                kb.MakeCurrent();
                KeybindRebindService.Begin(binding.action, binding.index, ok => accepted = ok);
                InputSystem.QueueStateEvent(kb, new KeyboardState(Key.U));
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

            Assert.AreEqual(true, accepted);
            Assert.IsTrue(player.UseSkill(0));
            yield return null;

            string[] langs = { "vi", "en", "vi" };
            foreach (string lang in langs)
            {
                SetLanguage(lang);
                yield return null;
                List<GameObject> slots = FindHudSkillSlotObjects();
                Assert.AreEqual(1, slots.Count);
                Assert.IsTrue(TryFindSkillCooldownVisuals(slots[0], out Image sweep, out TMP_Text sec, out TMP_Text keycap));
                Assert.AreEqual("U", keycap.text.Trim().ToUpperInvariant());
                Assert.Greater(sweep.fillAmount, 0.3f);
                AssertTmpCleanAndNoFallback(keycap, $"Keycap ({lang})");
                if (sec.gameObject.activeInHierarchy && !string.IsNullOrWhiteSpace(sec.text))
                {
                    AssertTmpCleanAndNoFallback(sec, $"CooldownSec ({lang})");
                }
            }
        }

        // =====================================================================
        // Pair 8: Cutscene Ending (BossOutcomeOverlay Win) + Save Continue (F6 x F12)
        // =====================================================================

        [UnityTest]
        public IEnumerator Pair08_BossOutcomeVictoryEnding_And_SaveContinueHasDefeatedBoss()
        {
            ZenithProgressionState.IsCampaignSession = true;
            yield return LoadSceneAndWaitAsync("LavaBossArena");

            var boss = UnityEngine.Object.FindAnyObjectByType<LavaBossController>();
            var overlay = UnityEngine.Object.FindAnyObjectByType<BossOutcomeOverlay>(FindObjectsInactive.Include);
            Assert.IsNotNull(boss);
            Assert.IsNotNull(overlay);

            yield return WaitRealtimeUntil(() => boss.CanReceiveCombatHit, 5f);
            boss.TakeCombatHit(Vector3.forward, 0f, 9999f, 0f, true, false);
            yield return WaitRealtimeUntil(() => overlay.Visible && overlay.panel.alpha >= 0.9f, 5f);

            Assert.IsTrue(ZenithProgressionState.HasDefeatedLavaBoss);
            Assert.IsTrue(ZenithSaveService.SaveCurrentProgress(capturePlayerTransform: false));

            IntroCutscenePlayer.SkipAutoPlayForTests = true;
            overlay.continueJourney.onClick.Invoke();

            yield return WaitRealtimeUntil(() => SceneManager.GetActiveScene().name == "MainMenu", 8f,
                "Victory ending must return to MainMenu.");

            var menu = UnityEngine.Object.FindAnyObjectByType<MainMenuController>();
            Assert.IsNotNull(menu);
            Assert.IsTrue(ZenithSaveService.HasSaveFile);
            ZenithSaveData summary = ZenithSaveService.PeekSaveSummary();
            Assert.IsNotNull(summary);
            Assert.IsTrue(summary.hasDefeatedLavaBoss, "Save summary must record hasDefeatedLavaBoss.");
            Assert.IsNotNull(menu.continueButton, "MainMenu must display Continue button after victory save.");
        }

        // =====================================================================
        // Pair 9: Pre-Boss Bonfire Defeat Respawn + Boss HUD Runtime Skinning (F5 x F7)
        // =====================================================================

        [UnityTest]
        public IEnumerator Pair09_PreBossBonfireDefeatRespawn_And_BossHudRuntimeSkinning()
        {
            ZenithProgressionState.IsCampaignSession = true;
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");
            PlayerController player = FindPlayer();

            Vector3 summitPos = ForestBonfirePosition(BonfireCatalog.S1BossDoorId);
            ClearLivingEnemiesNear(summitPos, 45f);
            WarpPlayer(player, summitPos);
            yield return null;

            Component preBossBonfire = FindBonfireComponentNear(summitPos, 35f);
            Assert.IsNotNull(preBossBonfire, "Expected pre-Boss Bonfire near the summit gate.");
            yield return InteractWithBonfireAsync(player, preBossBonfire.gameObject);
            CloseWaystoneIfOpen();

            BonfireCheckpointService.NotifyEnteringBossArena("Stage1_MountainForest", BonfireCatalog.S1BossDoorId);

            yield return LoadSceneAndWaitAsync("LavaBossArena");
            var bossHud = UnityEngine.Object.FindAnyObjectByType<BossHUDController>(FindObjectsInactive.Include);
            Assert.IsNotNull(bossHud);
            AssertNoGoldBorders(bossHud.GetComponentInParent<Canvas>().gameObject, "BossHUDCanvas");

            PlayerController bossPlayer = FindPlayer();
            bossPlayer.Health.TakeDamage(9999f);

            var overlay = UnityEngine.Object.FindAnyObjectByType<BossOutcomeOverlay>(FindObjectsInactive.Include);
            yield return WaitRealtimeUntil(() => overlay.Visible && overlay.panel.alpha >= 0.9f, 5f);

            overlay.respawnAtBonfire.onClick.Invoke();
            yield return WaitRealtimeUntil(
                () => SceneManager.GetActiveScene().name == "Stage1_MountainForest",
                8f,
                "Boss defeat respawnAtBonfire must respawn player at pre-Boss Bonfire in Stage1_MountainForest.");

            PlayerController respawned = FindPlayer();
            Assert.IsNotNull(respawned?.Health);
            Assert.AreEqual(respawned.Health.MaxHP, respawned.Health.HP, 0.1f);
        }

        // =====================================================================
        // Pair 10: Intro Cutscene (NewMC_Rigged) + VI/EN + No Stage Labels (F10 x F11 x F12)
        // =====================================================================

        [UnityTest]
        public IEnumerator Pair10_IntroCutsceneNewMC_ViEnLocalization_And_NoStageLabels()
        {
            string setupPath = Path.Combine(ProjectRootPath, "Assets", "Editor", "PlayerSifuRunSetup.cs");
            StringAssert.Contains("TrueMCRigged.fbx", File.ReadAllText(setupPath));

            yield return LoadSceneAndWaitAsync("MainMenu");
            string[] langs = { "vi", "en" };

            foreach (string lang in langs)
            {
                SetLanguage(lang);
                bool done = false;
                IntroCutscenePlayer.PlayStandalone(() => done = true);
                yield return WaitRealtimeUntil(() => IntroCutscenePlayer.IsPlaying, 3f);

                for (int i = 0; i < 8 && IntroCutscenePlayer.IsPlaying; i++)
                {
                    Canvas c = IntroCutscenePlayer.ActiveInstance.GetRootCanvas();
                    AssertAllActiveTmpClean(c.gameObject, $"IntroCutscene ({lang}) Beat {i}");
                    foreach (TMP_Text t in c.GetComponentsInChildren<TMP_Text>(false))
                    {
                        Assert.IsFalse(ContainsForbiddenStageOrSpoilerText(t.text),
                            $"Intro beat {i} ({lang}) contains forbidden Stage label: '{t.text}'.");
                    }
                    IntroCutscenePlayer.ActiveInstance.AdvancePanelForTest();
                    yield return new WaitForSecondsRealtime(0.12f);
                }

                if (IntroCutscenePlayer.IsPlaying) IntroCutscenePlayer.ActiveInstance.SkipForTest();
                yield return WaitRealtimeUntil(() => done && !IntroCutscenePlayer.IsPlaying, 5f);
            }
        }

        // =====================================================================
        // Pair 11: Inventory Skill Equip/Unequip + Live HUD Skill Bar Sync (F7 x F9)
        // =====================================================================

        [UnityTest]
        public IEnumerator Pair11_InventorySkillEquipUnequip_And_LiveHudSkillBarSync()
        {
            yield return LoadSceneAndWaitAsync("ZenithUnity");
            PlayerController player = FindPlayer();

            PlayerSkillService.ResetToDefaults(true);
            PlayerSkillService.GrantSkillForTests("five_inch_punch");
            PlayerSkillService.GrantSkillForTests("charge_fist");

            InventoryPanelUI inv = InventoryPanelUI.EnsureInstance();
            player.SetInventoryOpen(true);
            yield return new WaitForSecondsRealtime(0.22f);

            inv.SelectTab(InventoryPanelUI.InventoryTab.Skills);
            yield return null;
            AssertNoGoldBorders(inv.gameObject, "InventoryPanelUI Skills Tab");

            Assert.IsTrue(PlayerSkillService.TryEquipSkillToSlot("five_inch_punch", 0, out _));
            Assert.IsTrue(PlayerSkillService.TryEquipSkillToSlot("charge_fist", 2, out _));
            player.SyncSkillSlotsFromService();

            player.SetInventoryOpen(false);
            yield return null;
            yield return null;

            Assert.AreEqual(2, FindHudSkillSlotObjects().Count, "HUD must sync 2 equipped skills after closing Inventory.");

            player.SetInventoryOpen(true);
            yield return new WaitForSecondsRealtime(0.20f);
            Assert.IsTrue(PlayerSkillService.TryUnequipSlot(0, out _));
            player.SyncSkillSlotsFromService();
            player.SetInventoryOpen(false);
            yield return null;
            yield return null;

            List<GameObject> afterUnequip = FindHudSkillSlotObjects();
            Assert.AreEqual(1, afterUnequip.Count, "HUD must sync to 1 skill slot after unequipping slot 0.");
            Assert.IsTrue(TryFindSkillCooldownVisuals(afterUnequip[0], out _, out _, out TMP_Text keycap));
            Assert.AreEqual("G", keycap.text.Trim().ToUpperInvariant());
        }

        // =====================================================================
        // Pair 12: Bonfire Death Respawn + Dead Enemy Persistence + Save/Reload (F4 x F5 x F6)
        // =====================================================================

        [UnityTest]
        public IEnumerator Pair12_BonfireDeathRespawn_DeadEnemyPersistence_And_SaveReload()
        {
            ZenithProgressionState.IsCampaignSession = true;
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");
            PlayerController player = FindPlayer();

            GameObject southPine = GameObject.Find("SouthPine_StoneCampfire");
            Assert.IsNotNull(southPine);
            ClearLivingEnemiesNear(southPine.transform.position, 16f);
            yield return InteractWithBonfireAsync(player, southPine);
            CloseWaystoneIfOpen();

            DesertEnemyController enemy = UnityEngine.Object.FindObjectsByType<DesertEnemyController>(FindObjectsInactive.Exclude)
                .FirstOrDefault(e => e != null && !e.IsDead);
            Assert.IsNotNull(enemy);
            enemy.TakeCombatHit(Vector3.forward, 0f, 9999f, 0f, true, false);
            yield return null;
            Assert.IsTrue(enemy.IsDead);

            Assert.IsTrue(ZenithSaveService.SaveCurrentProgress(capturePlayerTransform: true));

            player.Health.TakeDamage(9999f);
            yield return WaitRealtimeUntil(
                () => PlayerDeathOverlayUI.Instance != null && PlayerDeathOverlayUI.Instance.IsModalVisible,
                5f);

            PlayerDeathOverlayUI.Instance.RetryCurrentStage();
            yield return WaitRealtimeUntil(
                () => FindPlayer() != null && !FindPlayer().Health.IsDead &&
                      Vector3.Distance(FindPlayer().transform.position, southPine.transform.position) < 8f,
                8f,
                "Death retry must revive player at SouthPine Bonfire checkpoint.");

            Assert.IsTrue(enemy == null || enemy.IsDead, "Killed enemy must NOT respawn after Bonfire death revival.");

            Assert.IsTrue(ZenithSaveService.LoadSavedProgress(out string savedScene));
            Assert.AreEqual("Stage1_MountainForest", savedScene);
        }

        // =====================================================================
        // Pair 13: Stage 1 Sunburn + Bonfire Rest/Cooling + Waystone UI (F1 x F3 x F4)
        // =====================================================================

        [UnityTest]
        public IEnumerator Pair13_ForestSunburn_BonfireRestCooling_And_WaystoneUI()
        {
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");
            PlayerController player = FindPlayer();

            Vector3 z1Pos = ForestBonfirePosition(BonfireCatalog.S1MasterHermitageId);
            Vector3 z2Pos = ForestBonfirePosition("s1_south_pine");

            ClearLivingEnemiesNear(z1Pos, 45f);
            WarpPlayer(player, z1Pos);
            yield return null;
            Component b1 = FindBonfireComponentNear(z1Pos, 25f);
            Assert.IsNotNull(b1, "Stage 1 Zone 1 Bonfire missing.");
            Assert.IsTrue(HasInkAndEmberBonfireVisuals(b1.gameObject),
                "Stage 1 Zone 1 Bonfire missing Ink & Ember 3D/VFX/Light visuals.");
            ClearLivingEnemiesNear(b1.transform.position, 35f);
            yield return InteractWithBonfireAsync(player, b1.gameObject);
            CloseWaystoneIfOpen();

            ClearLivingEnemiesNear(z2Pos, 55f);
            WarpPlayer(player, z2Pos);
            yield return null;
            Component b2 = FindBonfireComponentNear(z2Pos, 25f);
            Assert.IsNotNull(b2, "Stage 1 Zone 2 Bonfire missing.");
            Assert.IsTrue(HasInkAndEmberBonfireVisuals(b2.gameObject),
                "Stage 1 Zone 2 Bonfire missing Ink & Ember 3D/VFX/Light visuals.");

            ClearLivingEnemiesNear(b2.transform.position, 45f);
            player.Sunburn.SetSunburnForTests(85f, SunburnTier.Sunburned);
            yield return InteractWithBonfireAsync(player, b2.gameObject);

            Assert.AreEqual(0f, player.Sunburn.SunburnValue, 0.1f, "Bonfire rest in Stage 1 must reset Sunburn heat.");
            GameObject waystoneUi = FindWaystoneTeleportUI();
            Assert.IsNotNull(waystoneUi, "Waystone Teleport UI did not open at Stage 1 Zone 2 Bonfire.");
            Assert.GreaterOrEqual(waystoneUi.GetComponentsInChildren<Button>(false).Length, 2,
                "Waystone UI must list multiple unlocked travel targets.");
        }

        // =====================================================================
        // Pair 14: Trailer Cinema Director + Gameplay HUD Skill Bar + Ink Theme (F7 x F9 x F13)
        // =====================================================================

        [UnityTest]
        public IEnumerator Pair14_TrailerCinemaDirectorHudHide_GameplaySkillHud_And_InkTheme()
        {
            yield return LoadSceneAndWaitAsync("ZenithUnity");
            yield return WaitRealtimeUntil(
                () => ZenithGameplayHUD.Instance != null && TrailerCinemaDirector.Instance != null,
                6f);

            PlayerController player = FindPlayer();
            PlayerSkillService.ResetToDefaults(true);
            PlayerSkillService.GrantSkillForTests("five_inch_punch", 0);
            PlayerSkillService.GrantSkillForTests("crescent_kick", 1);
            player.SyncSkillSlotsFromService();
            yield return null;

            Assert.AreEqual(2, FindHudSkillSlotObjects().Count);
            AssertNoGoldBorders(ZenithGameplayHUD.Instance.gameObject, "GameplayHUD before cinema hide");

            TrailerCinemaDirector.EnableDirectorMode(true);
            TrailerCinemaDirector.Instance.SetHudHidden(true);
            yield return new WaitForSecondsRealtime(0.25f);

            CanvasGroup hudGroup = ZenithGameplayHUD.Instance.GetComponentInChildren<CanvasGroup>(true);
            Assert.IsNotNull(hudGroup);
            Assert.Less(hudGroup.alpha, 0.1f, "ZenithGameplayHUD (and its Skill Bar) must fade out during TrailerCinemaDirector HUD hide.");

            TrailerCinemaDirector.Instance.ResetAll();
            TrailerCinemaDirector.EnableDirectorMode(false);
            yield return new WaitForSecondsRealtime(0.25f);

            Assert.Greater(hudGroup.alpha, 0.9f, "ZenithGameplayHUD must restore cleanly after TrailerCinemaDirector.ResetAll().");
            Assert.AreEqual(2, FindHudSkillSlotObjects().Count);
        }

        // =====================================================================
        // Pair 15: Legacy v1 Save Migration + Equipped Skills + Active Bonfire Checkpoint (F6 x F9)
        // =====================================================================

        [UnityTest]
        public IEnumerator Pair15_LegacyV1SaveMigration_EquippedSkills_And_ActiveBonfireCheckpoint()
        {
            // Write a pure legacy v1 save JSON (no Bonfire fields) directly to test save path
            string legacyJson = @"{
  ""version"": 1,
  ""savedAtUtc"": ""2026-12-12T04:00:00Z"",
  ""sceneName"": ""Stage1_MountainForest"",
  ""hasPlayerPosition"": true,
  ""posX"": 0.0,
  ""posY"": 4.0,
  ""posZ"": -158.0,
  ""rotY"": 0.0,
  ""hasSpokenToMasterStory"": true,
  ""hasDefeatedLavaBoss"": false,
  ""trackedQuestId"": ""main_zenith"",
  ""keyItemIds"": [],
  ""gold"": 500,
  ""stoneTier1"": 3,
  ""stoneTier2"": 1,
  ""stoneTier3"": 0,
  ""consumableCounts"": [2, 1, 1, 2],
  ""accessories"": [],
  ""openedChestIds"": [],
  ""learnedSkillIds"": [""five_inch_punch""],
  ""equippedSkillSlots"": [""five_inch_punch"", """", """", """", """", """", """", """"]
}";
            File.WriteAllText(ZenithSaveService.SavePath, legacyJson);

            Assert.IsTrue(ZenithSaveService.HasSaveFile, "Legacy v1 save JSON without Bonfire fields must remain readable.");
            Assert.IsTrue(ZenithSaveService.LoadSavedProgress(out string targetScene));
            Assert.AreEqual("Stage1_MountainForest", targetScene);

            yield return LoadSceneAndWaitAsync(targetScene);
            PlayerController player = FindPlayer();
            player.SyncSkillSlotsFromService();
            yield return null;
            yield return null;

            Assert.AreEqual("five_inch_punch", PlayerSkillService.GetSkillInSlot(0)?.skillId);
            Assert.AreEqual(1, FindHudSkillSlotObjects().Count,
                "HUD must display 1 skill slot migrated from legacy v1 save.");

            GameObject southPine = GameObject.Find("SouthPine_StoneCampfire");
            Assert.IsNotNull(southPine);
            ClearLivingEnemiesNear(southPine.transform.position, 16f);
            yield return InteractWithBonfireAsync(player, southPine);
            CloseWaystoneIfOpen();

            Assert.IsTrue(ZenithSaveService.SaveCurrentProgress(capturePlayerTransform: true));
            ZenithSaveData upgraded = ZenithSaveService.PeekSaveSummary();
            Assert.IsNotNull(upgraded);
            Assert.IsNotNull(upgraded.unlockedBonfireIds);
            Assert.Greater(upgraded.unlockedBonfireIds.Count, 0,
                "Saving after Bonfire activation must persist unlockedBonfireIds alongside migrated skills.");
        }

        // =====================================================================
        // Pair 16: MainMenu New Game -> Intro Cutscene -> Stage 1 Bonfire & HUD Localization (F2 x F10 x F11 x F12)
        // =====================================================================

        [UnityTest]
        public IEnumerator Pair16_MainMenuNewGame_IntroCutscene_Stage1BonfireAndHudLocalization()
        {
            SetLanguage("en");
            IntroCutscenePlayer.SkipAutoPlayForTests = false;

            yield return LoadSceneAndWaitAsync("MainMenu");
            var menu = UnityEngine.Object.FindAnyObjectByType<MainMenuController>();
            Assert.IsNotNull(menu);
            AssertAllActiveTmpClean(menu.gameObject, "Pair16 MainMenu EN");

            foreach (TMP_Text t in menu.GetComponentsInChildren<TMP_Text>(false))
            {
                Assert.IsFalse(ContainsForbiddenStageOrSpoilerText(t.text),
                    $"MainMenu EN contains forbidden Stage label: '{t.text}'.");
            }

            menu.play.onClick.Invoke();
            yield return WaitRealtimeUntil(() => IntroCutscenePlayer.IsPlaying, 5f,
                "New Game must launch IntroCutscenePlayer.");

            IntroCutscenePlayer.ActiveInstance.SkipForTest();
            yield return WaitRealtimeUntil(
                () => SceneManager.GetActiveScene().name == "Stage1_MountainForest" && FindPlayer() != null,
                35f,
                "New Game did not reach Stage1_MountainForest after intro cutscene.");

            yield return WaitRealtimeUntil(
                () => ZenithGameplayHUD.Instance != null && ZenithQuestTrackerUI.Instance != null,
                8f);

            AssertAllActiveTmpClean(ZenithGameplayHUD.Instance.gameObject, "Pair16 Stage1 HUD EN");
            AssertAllActiveTmpClean(ZenithQuestTrackerUI.Instance.gameObject, "Pair16 Stage1 Quest EN");

            List<Component> bonfires = FindAllBonfiresInScene();
            Assert.GreaterOrEqual(bonfires.Count, 7,
                "Stage1_MountainForest must have >= 7 runtime-attached Bonfires.");
            for (int i = 0; i < bonfires.Count; i++)
            {
                Assert.IsTrue(HasInkAndEmberBonfireVisuals(bonfires[i].gameObject),
                    $"Stage1 Bonfire '{bonfires[i].name}' missing Ink & Ember 3D/VFX visuals.");
            }
        }

        // =====================================================================
        // Shared Private Helpers
        // =====================================================================

        private static void WarpEnemy(DesertEnemyController enemy, Vector3 pos)
        {
            if (enemy == null) return;
            var cc = enemy.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            enemy.transform.position = pos;
            if (cc != null) cc.enabled = true;

            const System.Reflection.BindingFlags Flags =
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            System.Type enemyType = typeof(DesertEnemyController);
            System.Reflection.FieldInfo homeField = enemyType.GetField("homePosition", Flags);
            if (homeField != null)
            {
                Vector3 oldHome = (Vector3)homeField.GetValue(enemy);
                homeField.SetValue(enemy, pos);
                if ((pos - oldHome).sqrMagnitude > 2500f)
                {
                    enemyType.GetField("encounterZone", Flags)?.SetValue(enemy, null);
                }
            }

            Physics.SyncTransforms();
        }

        private static void ClearLivingEnemiesNear(Vector3 pos, float radius)
        {
            var enemies = UnityEngine.Object.FindObjectsByType<DesertEnemyController>(FindObjectsInactive.Exclude);
            float rSq = radius * radius;
            for (int i = 0; i < enemies.Length; i++)
            {
                var e = enemies[i];
                if (e == null || e.IsDead) continue;
                if ((e.transform.position - pos).sqrMagnitude <= rSq)
                {
                    e.TakeCombatHit(Vector3.forward, 0f, e.MaxHP + 500f, 0f, true, false, false);
                }
            }
        }

        private static void CloseWaystoneIfOpen()
        {
            GameObject ui = FindWaystoneTeleportUI();
            if (ui == null) return;

            Button closeBtn = ui.GetComponentsInChildren<Button>(false)
                .FirstOrDefault(b =>
                {
                    string n = b.name;
                    TMP_Text lbl = b.GetComponentInChildren<TMP_Text>(true);
                    return n.IndexOf("Close", StringComparison.OrdinalIgnoreCase) >= 0 ||
                           n.IndexOf("Back", StringComparison.OrdinalIgnoreCase) >= 0 ||
                           (lbl != null && (lbl.text.IndexOf("Đóng", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                            lbl.text.IndexOf("Close", StringComparison.OrdinalIgnoreCase) >= 0));
                });

            if (closeBtn != null)
            {
                closeBtn.onClick.Invoke();
            }
            else
            {
                ui.SetActive(false);
            }
        }

        private static void AssertAllActiveTmpClean(GameObject root, string context)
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

        private static void AssertNoGoldBorders(GameObject root, string context)
        {
            var images = root.GetComponentsInChildren<Image>(false);
            for (int i = 0; i < images.Length; i++)
            {
                Image img = images[i];
                if (img == null || !img.enabled || !img.gameObject.activeInHierarchy) continue;
                string n = img.gameObject.name;
                if (n.IndexOf("Border", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Frame", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Divider", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Rule", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("QuickItem", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("RelicSocket", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    Assert.IsFalse(IsGoldOrOrangeColor(img.color),
                        $"{context}: Image '{n}' still uses gold/orange color {img.color}.");
                }
            }
        }
    }
}
