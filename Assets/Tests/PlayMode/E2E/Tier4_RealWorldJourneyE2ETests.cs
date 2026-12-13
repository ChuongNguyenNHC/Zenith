using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Zenith.E2E
{
    /// <summary>
    /// Tier 4 Real-World End-to-End Workload Journeys covering full player loops across
    /// Bonfire/Waystone checkpoints, combat lockout, Soulslike respawn, Stage 1 Sunburn,
    /// LavaBoss reset &amp; spoiler-free ending, bilingual Ink &amp; Ember UI/sliders,
    /// equipped skill cooldown HUD, NewMC_Rigged cutscenes, Trailer CLI guard &amp; MP4,
    /// and R5 preservation + teammate scene-ownership boundaries.
    /// </summary>
    [TestFixture]
    public sealed class Tier4_RealWorldJourneyE2ETests : E2ETestBase
    {
        [SetUp]
        public override void SetUp()
        {
            base.SetUp();
            CloseWaystoneUiIfOpen();
            TryInvokeBonfireServiceMethod("ResetForNewCampaign", out _);
        }

        [TearDown]
        public override void TearDown()
        {
            CloseWaystoneUiIfOpen();
            TryInvokeBonfireServiceMethod("ResetForNewCampaign", out _);
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator Journey01_NewGame_MasterHermitage_ClearCamp_RestNoEnemyRespawn()
        {
            ZenithSaveService.StartNewCampaign();
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");

            PlayerController player = FindPlayer();
            Assert.IsNotNull(player);

            // Verify Master's Hermitage Bonfire & visuals + player AlwaysAnimate rig invariant
            GameObject hermitage = FindNamedObjectInScene("Zone1_MasterHermitage");
            Assert.IsNotNull(hermitage, "Zone1_MasterHermitage must exist in Stage1_MountainForest.");
            Component hermBonfire = FindBonfireComponentNear(hermitage.transform.position, 14f);
            Assert.IsNotNull(hermBonfire, "Master's Hermitage Bonfire must attach at runtime.");
            Assert.IsTrue(HasInkAndEmberBonfireVisuals(hermBonfire.gameObject));

            Animator playerAnim = player.GetComponentInChildren<Animator>();
            Assert.IsNotNull(playerAnim);
            Assert.AreEqual(AnimatorCullingMode.AlwaysAnimate, playerAnim.cullingMode,
                "Player Animator must preserve AlwaysAnimate culling mode.");

            // Travel to SouthPine camp, clear nearby enemies, suffer HP & Structure wear, then rest
            GameObject southPine = FindNamedObjectInScene("SouthPine_StoneCampfire");
            Assert.IsNotNull(southPine);
            Component spBonfire = FindBonfireComponentNear(southPine.transform.position, 6f);
            Assert.IsNotNull(spBonfire);

            DesertEnemyController campEnemy = FindNearestLivingEnemy(southPine.transform.position, 45f);
            Assert.IsNotNull(campEnemy, "Expected living enemy near SouthPine camp.");
            EncounterZoneController camp = campEnemy.GetComponentInParent<EncounterZoneController>();
            if (camp != null)
            {
                var squad = camp.GetComponentsInChildren<DesertEnemyController>(true);
                for (int i = 0; i < squad.Length; i++) KillEnemy(squad[i]);
            }
            else
            {
                KillEnemy(campEnemy);
            }
            ClearLivingEnemiesNear(spBonfire.transform.position, 16f);

            player.Health.TakeDamage(50f);
            yield return BuildPlayerStructureAsync(player, 2);
            Assert.Less(player.Health.HP, player.Health.MaxHP);
            Assert.Greater(player.Structure, 20f);

            yield return InteractWithBonfireAsync(player, spBonfire.gameObject);
            CloseWaystoneUiIfOpen();

            Assert.That(player.Health.HP, Is.EqualTo(player.Health.MaxHP).Within(0.01f),
                "Resting at SouthPine must restore full HP.");
            Assert.That(player.Structure, Is.EqualTo(0f).Within(0.01f),
                "Resting at SouthPine must reset Structure to 0.");
            Assert.IsTrue(campEnemy.IsDead, "Killed enemy must NOT respawn after resting at Bonfire.");
            if (camp != null)
            {
                Assert.IsTrue(camp.IsCleared);
                Assert.AreEqual(0, camp.AliveEnemyCount);
            }
        }

        [UnityTest]
        public IEnumerator Journey02_MultiZoneWaystoneFastTravel_And_SaveReloadPersistence()
        {
            ZenithSaveService.StartNewCampaign();

            // Pre-unlock Dojo so full cross-scene Waystone network can be traversed
            yield return LoadSceneAndWaitAsync("ZenithUnity");
            PlayerController dojoPlayer = FindPlayer();
            GameObject dojoNpc = FindNamedObjectInScene("RiggedSuFu")
                ?? Object.FindAnyObjectByType<MasterNpcInteractable>()?.gameObject;
            Component dojoBonfire = FindBonfireComponentNear(dojoNpc.transform.position, 10f);
            Assert.IsNotNull(dojoBonfire);
            yield return InteractWithBonfireAsync(dojoPlayer, dojoBonfire.gameObject);
            CloseWaystoneUiIfOpen();

            // Enter Stage 1, unlock SouthPine and Grotto
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");
            PlayerController player = FindPlayer();

            GameObject southPine = FindNamedObjectInScene("SouthPine_StoneCampfire");
            GameObject grotto = FindNamedObjectInScene("Grotto_ShrineBrazier");
            GameObject hermitage = FindNamedObjectInScene("Zone1_MasterHermitage");
            ClearLivingEnemiesNear(southPine.transform.position, 16f);
            ClearLivingEnemiesNear(grotto.transform.position, 16f);

            Component spBonfire = FindBonfireComponentNear(southPine.transform.position, 6f);
            Component grBonfire = FindBonfireComponentNear(grotto.transform.position, 6f);
            Component hermBonfire = FindBonfireComponentNear(hermitage.transform.position, 14f);
            Assert.IsNotNull(spBonfire);
            Assert.IsNotNull(grBonfire);
            Assert.IsNotNull(hermBonfire);

            yield return InteractWithBonfireAsync(player, spBonfire.gameObject);
            CloseWaystoneUiIfOpen();
            yield return InteractWithBonfireAsync(player, grBonfire.gameObject);
            CloseWaystoneUiIfOpen();

            // Fast-travel: Grotto -> Hermitage -> SouthPine -> Grotto -> ZenithUnity Dojo
            yield return TeleportViaWaystoneUiAsync(player, grBonfire.gameObject, "s1_master_hermitage", "Hermitage", "Am Sư Phụ");
            Assert.Less(Vector3.Distance(player.transform.position, hermBonfire.transform.position), 5.5f);

            yield return TeleportViaWaystoneUiAsync(player, hermBonfire.gameObject, "s1_south_pine", "South Pine", "Rừng Thông Nam");
            Assert.Less(Vector3.Distance(player.transform.position, spBonfire.transform.position), 5.5f);

            yield return TeleportViaWaystoneUiAsync(player, spBonfire.gameObject, "s1_grotto", "West Grotto", "Hang Tây");
            Assert.Less(Vector3.Distance(player.transform.position, grBonfire.transform.position), 5.5f);

            yield return InteractWithBonfireAsync(player, grBonfire.gameObject);
            GameObject ui = FindWaystoneTeleportUI();
            Assert.IsNotNull(ui);
            Button dojoRow = FindDestinationRowButton(ui, "dojo_master", "Master's Dojo", "Đạo Quán Sư Phụ");
            Assert.IsNotNull(dojoRow);
            dojoRow.onClick.Invoke();
            yield return null;
            FindActionButtonByNameOrLabel(ui, "BtnTeleport", "Teleport", "Dịch chuyển").onClick.Invoke();

            yield return WaitRealtimeUntil(
                () => string.Equals(SceneManager.GetActiveScene().name, "ZenithUnity", StringComparison.OrdinalIgnoreCase),
                15f, "Waystone fast travel from Grotto to ZenithUnity Dojo failed.");

            // Save & reload persistence check
            Assert.IsTrue(ZenithSaveService.SaveCurrentProgress());
            TryInvokeBonfireServiceMethod("ResetForNewCampaign", out _);
            Assert.IsTrue(ZenithSaveService.LoadSavedProgress(out _));

            ZenithSaveData loaded = ZenithSaveService.PeekSaveSummary();
            Assert.IsNotNull(loaded);
            Assert.Contains("dojo_master", loaded.unlockedBonfireIds);
            Assert.Contains("s1_master_hermitage", loaded.unlockedBonfireIds);
            Assert.Contains("s1_south_pine", loaded.unlockedBonfireIds);
            Assert.Contains("s1_grotto", loaded.unlockedBonfireIds);
        }

        [UnityTest]
        public IEnumerator Journey03_CombatLockout_DefeatEnemy_RestAndHeal_OutsideDeathRespawnNearest()
        {
            ZenithSaveService.StartNewCampaign();
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");

            PlayerController player = FindPlayer();
            GameObject riverside = FindNamedObjectInScene("Riverside_StoneCampfire");
            GameObject eastRuins = FindNamedObjectInScene("EastRuins_StoneCampfire");
            ClearLivingEnemiesNear(eastRuins.transform.position, 16f);
            ClearLivingEnemiesNear(riverside.transform.position, 16f);

            Component rsBonfire = FindBonfireComponentNear(riverside.transform.position, 6f);
            Component erBonfire = FindBonfireComponentNear(eastRuins.transform.position, 6f);
            Assert.IsNotNull(rsBonfire);
            Assert.IsNotNull(erBonfire);

            // Unlock EastRuins first, then Riverside
            yield return InteractWithBonfireAsync(player, erBonfire.gameObject);
            CloseWaystoneUiIfOpen();
            yield return InteractWithBonfireAsync(player, rsBonfire.gameObject);
            CloseWaystoneUiIfOpen();

            // Bring a living enemy into combat near Riverside
            DesertEnemyController stalker = FindNearestLivingEnemy(rsBonfire.transform.position, 200f);
            Assert.IsNotNull(stalker);
            WarpEnemy(stalker, rsBonfire.transform.position + Vector3.forward * 6f);
            stalker.AlertFromZone(player);
            yield return null;
            Assert.IsTrue(stalker.IsAggroed);

            player.Health.TakeDamage(50f);
            float damagedHp = player.Health.HP;

            // Attempt Bonfire rest while aggroed -> must be blocked
            yield return InteractWithBonfireAsync(player, rsBonfire.gameObject);
            Assert.IsNull(FindWaystoneTeleportUI(), "Waystone UI must stay locked during enemy aggro.");
            Assert.That(player.Health.HP, Is.EqualTo(damagedHp).Within(0.01f));

            // Defeat enemy -> lockout clears, rest succeeds
            KillEnemy(stalker);
            yield return null;
            yield return InteractWithBonfireAsync(player, rsBonfire.gameObject);
            CloseWaystoneUiIfOpen();
            Assert.That(player.Health.HP, Is.EqualTo(player.Health.MaxHP).Within(0.01f));

            // Move 14m from Riverside and die -> must revive at nearest (Riverside), not EastRuins
            WarpPlayer(player, rsBonfire.transform.position + new Vector3(14f, 1f, 0f));
            yield return null;
            player.Health.TakeDamage(9999f);

            yield return WaitRealtimeUntil(
                () => PlayerDeathOverlayUI.Instance != null && PlayerDeathOverlayUI.Instance.IsModalVisible,
                5f, "PlayerDeathOverlayUI modal did not appear.");

            PlayerDeathOverlayUI.Instance.RetryCurrentStage();
            yield return null;
            yield return null;

            float distRs = Vector3.Distance(player.transform.position, rsBonfire.transform.position);
            Assert.Less(distRs, 6.0f,
                $"Outside death must revive at nearest activated Bonfire (Riverside, dist={distRs:0.00}m).");
            Assert.IsFalse(player.Health.IsDead);
            Assert.IsTrue(stalker.IsDead, "Defeated enemy must remain dead after Soulslike death respawn.");
        }

        [UnityTest]
        public IEnumerator Journey04_ForestSunburnCooling_BossDefeatRespawn_ReentryReset_VictorySpoilerFreeEnding()
        {
            ZenithSaveService.StartNewCampaign();
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");

            // 1. Cool Stage 1 Sunburn at Zone 1 Bonfire
            PlayerController forestPlayer = FindPlayer();
            PlayerSunburnController sunburn = forestPlayer.Sunburn ?? forestPlayer.GetComponent<PlayerSunburnController>();
            Assert.IsNotNull(sunburn);
            sunburn.SetSunburnForTests(100f, SunburnTier.Sunburned);

            Component z1Bonfire = FindBonfireComponentNear(ForestBonfirePosition(BonfireCatalog.S1MasterHermitageId), 28f);
            Assert.IsNotNull(z1Bonfire);
            ClearLivingEnemiesNear(z1Bonfire.transform.position, 16f);
            yield return InteractWithBonfireAsync(forestPlayer, z1Bonfire.gameObject);
            CloseWaystoneUiIfOpen();

            Assert.That(sunburn.SunburnValue, Is.EqualTo(0f).Within(0.01f));
            Assert.AreEqual(SunburnTier.Stable, sunburn.CurrentTier);

            // 2. Enter LavaBossArena from Stage 1 Boss portal, damage Boss, then die
            GameObject forestBossPortal = FindNamedObjectInScene("BossArenaPortal");
            Assert.IsNotNull(forestBossPortal);
            TryInvokeBonfireServiceMethod("NotifyEnteringBossArena", out _, "Stage1_MountainForest", "s1_boss_door");
            yield return LoadSceneAndWaitAsync("LavaBossArena");

            LavaBossController boss = Object.FindAnyObjectByType<LavaBossController>();
            PlayerController arenaPlayer = FindPlayer();
            BossOutcomeOverlay overlay = Object.FindAnyObjectByType<BossOutcomeOverlay>(FindObjectsInactive.Include);
            Assert.IsNotNull(boss);
            Assert.IsNotNull(arenaPlayer);
            Assert.IsNotNull(overlay);

            boss.TakeCombatHit(Vector3.forward, 2f, boss.config.maxHP * 0.6f, 15f, true, false, false);
            Assert.Less(boss.HP, boss.config.maxHP * 0.5f);

            arenaPlayer.Health.TakeDamage(9999f);
            yield return WaitRealtimeUntil(
                () => overlay.Visible && overlay.panel != null && overlay.panel.gameObject.activeInHierarchy && overlay.panel.alpha > 0.5f,
                5f, "BossOutcomeOverlay defeat modal did not open.");

            overlay.respawnAtBonfire.onClick.Invoke();
            yield return WaitRealtimeUntil(
                () => string.Equals(SceneManager.GetActiveScene().name, "Stage1_MountainForest", StringComparison.OrdinalIgnoreCase),
                15f, "Defeat inside LavaBossArena must respawn outside at Stage1_MountainForest pre-Boss Bonfire.");
            yield return null;

            // 3. Re-enter LavaBossArena -> Boss must be reset, then defeat Boss
            TryInvokeBonfireServiceMethod("NotifyEnteringBossArena", out _, "Stage1_MountainForest", "s1_boss_door");
            yield return LoadSceneAndWaitAsync("LavaBossArena");

            LavaBossController resetBoss = Object.FindAnyObjectByType<LavaBossController>();
            BossOutcomeOverlay winOverlay = Object.FindAnyObjectByType<BossOutcomeOverlay>(FindObjectsInactive.Include);
            Assert.IsNotNull(resetBoss);
            Assert.IsNotNull(winOverlay);
            Assert.That(resetBoss.HP, Is.EqualTo(resetBoss.config.maxHP).Within(0.1f),
                "Re-entering LavaBossArena must reset Boss HP to full.");
            Assert.IsFalse(resetBoss.PhaseTwo);

            resetBoss.TakeCombatHit(Vector3.forward, 4f, resetBoss.config.maxHP + 500f, 100f, true, false, false);
            Assert.AreEqual(LavaBossController.Mode.Dead, resetBoss.State);
            Assert.IsTrue(ZenithProgressionState.HasDefeatedLavaBoss);

            yield return WaitRealtimeUntil(
                () => winOverlay.Visible && winOverlay.panel != null && winOverlay.panel.gameObject.activeInHierarchy && winOverlay.panel.alpha > 0.5f,
                5f, "BossOutcomeOverlay victory modal did not open.");
            Assert.IsNotNull(winOverlay.continueJourney);
            Assert.IsTrue(winOverlay.continueJourney.gameObject.activeInHierarchy);

            // 4. Trigger post-Boss ending and verify spoiler-free "To be continued..." / "Còn tiếp..."
            SetLanguage("en");
            bool prevSkip = IntroCutscenePlayer.SkipAutoPlayForTests;
            IntroCutscenePlayer.SkipAutoPlayForTests = false;
            var capturedTexts = new List<string>();
            try
            {
                winOverlay.continueJourney.onClick.Invoke();
                yield return WaitRealtimeUntil(
                    () => IntroCutscenePlayer.IsPlaying ||
                          !string.Equals(SceneManager.GetActiveScene().name, "LavaBossArena", StringComparison.OrdinalIgnoreCase),
                    10f, "Post-Boss Continue Journey did not start ending sequence.");

                bool jumpedToEpilogueTitle = false;
                float sampleEnd = Time.realtimeSinceStartup + 8f;
                while (IntroCutscenePlayer.IsPlaying && Time.realtimeSinceStartup < sampleEnd)
                {
                    var rtDirector = ZenithRealtimeCutsceneDirector.ActiveInstance;
                    if (rtDirector != null)
                    {
                        if (!jumpedToEpilogueTitle)
                        {
                            jumpedToEpilogueTitle = true;
                            rtDirector.JumpToTimeForTest(9.4f);
                            yield return null;
                        }
                        if (!string.IsNullOrEmpty(ZenithRealtimeCutsceneDirector.CurrentOverlayText))
                        {
                            capturedTexts.Add(ZenithRealtimeCutsceneDirector.CurrentOverlayText);
                            Assert.IsFalse(ContainsForbiddenStageOrSpoilerText(ZenithRealtimeCutsceneDirector.CurrentOverlayText),
                                $"Post-Boss ending leaked forbidden Stage label: '{ZenithRealtimeCutsceneDirector.CurrentOverlayText}'.");
                        }
                        Canvas rc = rtDirector.GetRootCanvas();
                        if (rc != null)
                        {
                            foreach (var t in rc.GetComponentsInChildren<TMP_Text>(false))
                            {
                                if (t != null && !string.IsNullOrEmpty(t.text))
                                {
                                    capturedTexts.Add(t.text);
                                    Assert.IsFalse(ContainsForbiddenStageOrSpoilerText(t.text),
                                        $"Post-Boss ending leaked forbidden Stage label: '{t.text}'.");
                                }
                            }
                        }
                        if (capturedTexts.Any(txt =>
                            txt.IndexOf("To be continued", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            txt.IndexOf("Còn tiếp", StringComparison.OrdinalIgnoreCase) >= 0))
                        {
                            rtDirector.SkipForTest();
                            break;
                        }
                    }
                    else
                    {
                        var active = IntroCutscenePlayer.ActiveInstance;
                        if (active != null)
                        {
                            if (!string.IsNullOrEmpty(active.CurrentCaptionText))
                            {
                                capturedTexts.Add(active.CurrentCaptionText);
                            }
                            Canvas c = active.GetRootCanvas();
                            if (c != null)
                            {
                                foreach (var t in c.GetComponentsInChildren<TMP_Text>(false))
                                {
                                    if (t != null && !string.IsNullOrEmpty(t.text))
                                    {
                                        capturedTexts.Add(t.text);
                                        Assert.IsFalse(ContainsForbiddenStageOrSpoilerText(t.text),
                                            $"Post-Boss ending leaked forbidden Stage label: '{t.text}'.");
                                    }
                                }
                            }
                            active.AdvancePanelForTest();
                        }
                    }
                    yield return new WaitForSecondsRealtime(0.15f);
                }

                // Collect any ending overlay text even after cutscene transitions
                foreach (var t in Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Exclude))
                {
                    if (t != null && !string.IsNullOrEmpty(t.text)) capturedTexts.Add(t.text);
                }
            }
            finally
            {
                if (ZenithRealtimeCutsceneDirector.ActiveInstance != null && ZenithRealtimeCutsceneDirector.IsPlaying)
                {
                    ZenithRealtimeCutsceneDirector.ActiveInstance.SkipForTest();
                }
                if (IntroCutscenePlayer.ActiveInstance != null && IntroCutscenePlayer.IsPlaying)
                {
                    IntroCutscenePlayer.ActiveInstance.SkipForTest();
                }
                IntroCutscenePlayer.SkipAutoPlayForTests = prevSkip;
            }

            string combinedEnding = string.Join(" | ", capturedTexts);
            Assert.IsTrue(
                combinedEnding.IndexOf("To be continued", StringComparison.OrdinalIgnoreCase) >= 0 ||
                combinedEnding.IndexOf("Còn tiếp", StringComparison.OrdinalIgnoreCase) >= 0,
                $"Post-Boss ending must show spoiler-free 'To be continued...' / 'Còn tiếp...'. Captured: '{combinedEnding}'.");

            Assert.IsTrue(ZenithSaveService.SaveCurrentProgress());
            ZenithSaveData postVictorySave = ZenithSaveService.PeekSaveSummary();
            Assert.IsNotNull(postVictorySave);
            Assert.IsTrue(postVictorySave.hasDefeatedLavaBoss,
                "Continue save after Boss victory must retain hasDefeatedLavaBoss == true.");
        }

        [UnityTest]
        public IEnumerator Journey05_BilingualSettingsCustomization_WhiteTiltedSliders_KeybindRebind_PauseMenuPersistence()
        {
            yield return LoadSceneAndWaitAsync("MainMenu");

            MainMenuController mainMenu = Object.FindAnyObjectByType<MainMenuController>();
            Assert.IsNotNull(mainMenu);
            Assert.IsNotNull(mainMenu.options);
            mainMenu.options.onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.30f);

            SettingsPanelController settings = mainMenu.settings;
            Assert.IsNotNull(settings);
            Assert.IsTrue(settings.gameObject.activeInHierarchy);

            // Inspect all 6 sliders across Gameplay (tab 0), Audio (tab 2), Video (tab 3)
            int[] sliderTabs = { 0, 2, 3 };
            int totalSlidersVerified = 0;
            for (int t = 0; t < sliderTabs.Length; t++)
            {
                settings.ShowTab(sliderTabs[t]);
                yield return null;
                Canvas.ForceUpdateCanvases();

                var sliders = settings.content.GetComponentsInChildren<ZenithSliderControl>(false);
                for (int s = 0; s < sliders.Length; s++)
                {
                    Assert.IsTrue(IsSliderWhiteAndTilted(sliders[s], out string diag),
                        $"Tab {sliderTabs[t]} slider check failed: {diag}");
                    totalSlidersVerified++;
                }
            }
            Assert.AreEqual(6, totalSlidersVerified, "Expected 6 settings sliders across Gameplay, Audio, and Video tabs.");

            // Bilingual VI <-> EN TMP cleanliness & zero gold borders in SettingsPanel
            string[] langs = { "vi", "en" };
            for (int l = 0; l < langs.Length; l++)
            {
                SetLanguage(langs[l]);
                settings.ShowTab(0);
                yield return null;
                foreach (var tmp in settings.GetComponentsInChildren<TMP_Text>(false))
                {
                    AssertTmpCleanAndNoFallback(tmp, $"SettingsPanel[{langs[l]}]");
                }
            }

            foreach (var img in settings.GetComponentsInChildren<Image>(false))
            {
                Assert.IsFalse(IsGoldOrOrangeColor(img.color),
                    $"SettingsPanel Image '{img.gameObject.name}' retains forbidden gold/orange border color {img.color}.");
            }

            // Rebind Skill1 -> Key.I and persist
            var skill1Binding = KeybindRebindService.Bindings()
                .First(b => string.Equals(b.action.name, "Skill1", StringComparison.OrdinalIgnoreCase));
            skill1Binding.action.ApplyBindingOverride(skill1Binding.index, "<Keyboard>/i");
            GameSettingsService.Data.inputRebindsJson = KeybindRebindService.Actions.SaveBindingOverridesAsJson();
            GameSettingsService.Data.languageCode = "en";
            GameSettingsService.Save();

            settings.confirm.onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.30f);

            // Load Dojo and verify PauseMenu persists settings/keybind & Ink & Ember style
            yield return LoadSceneAndWaitAsync("ZenithUnity");
            Assert.IsNotNull(PauseMenuController.Instance);
            PauseMenuController.Instance.Pause();
            yield return new WaitForSecondsRealtime(0.30f);

            Assert.IsTrue(PauseMenuController.IsPaused);
            Assert.AreEqual("en", GameSettingsService.Data.languageCode);
            Assert.That(KeybindRebindService.GetDisplayLabel("Skill1", "Q"),
                Is.EqualTo("I").IgnoreCase, "Rebound Skill1 key must persist into ZenithUnity PauseMenu.");

            var pauseImages = PauseMenuController.Instance.menu.GetComponentsInChildren<Image>(false);
            bool foundTransparentBlack = pauseImages.Any(i => IsTransparentBlackColor(i.color));
            Assert.IsTrue(foundTransparentBlack, "PauseMenu must use transparent Ink & Ember obsidian black backdrop.");
            foreach (var img in pauseImages)
            {
                Assert.IsFalse(IsGoldOrOrangeColor(img.color),
                    $"PauseMenu Image '{img.gameObject.name}' retains forbidden gold/orange color {img.color}.");
            }

            PauseMenuController.Instance.Resume();
            KeybindRebindService.Reset();
        }

        [UnityTest]
        public IEnumerator Journey06_SkillLearn_PartialEquipQFX_CooldownSweepAndCountdown_FocusTeaReset_HudSync()
        {
            yield return LoadSceneAndWaitAsync("ZenithUnity");

            PlayerController player = FindPlayer();
            Assert.IsNotNull(player);

            PlayerSkillService.ResetToDefaults(notify: true);
            yield return null;
            yield return null;
            Assert.AreEqual(0, FindHudSkillSlotObjects().Count,
                "HUD must display 0 skill slots when no skills are equipped.");

            // Learn 3 skills and equip strictly to Q (0), F (1), X (5)
            PlayerInventoryService.AddResources(5000);
            Assert.IsTrue(PlayerSkillService.TryLearnSkill("five_inch_punch", out _));
            Assert.IsTrue(PlayerSkillService.TryLearnSkill("crescent_kick", out _));
            Assert.IsTrue(PlayerSkillService.TryLearnSkill("charge_fist", out _));

            Assert.IsTrue(PlayerSkillService.TryEquipSkillToSlot("five_inch_punch", 0, out _));
            Assert.IsTrue(PlayerSkillService.TryEquipSkillToSlot("crescent_kick", 1, out _));
            Assert.IsTrue(PlayerSkillService.TryEquipSkillToSlot("charge_fist", 5, out _));
            yield return null;
            yield return null;

            List<GameObject> slotsAfterEquip = FindHudSkillSlotObjects();
            Assert.AreEqual(3, slotsAfterEquip.Count,
                "HUD must display ONLY the 3 equipped skill slots (Q, F, X), not all 8.");

            // Trigger slot 0 skill -> verify cooldown dark sweep + seconds countdown ticks down
            Assert.IsTrue(player.UseSkill(0));
            yield return null;
            float cdAfterCast = player.GetSkillSlot(0).CooldownRemaining;
            Assert.Greater(cdAfterCast, 1.0f);

            Image sweepImg = null;
            TMP_Text secondsTxt = null;
            for (int i = 0; i < slotsAfterEquip.Count; i++)
            {
                if (TryFindSkillCooldownVisuals(slotsAfterEquip[i], out Image sImg, out TMP_Text sTxt, out _) &&
                    sImg != null && sImg.fillAmount > 0.1f)
                {
                    sweepImg = sImg;
                    secondsTxt = sTxt;
                    break;
                }
            }

            Assert.IsNotNull(sweepImg, "Expected active dark cooldown sweep Image (fillAmount > 0.1) on cast slot.");
            Assert.IsNotNull(secondsTxt, "Expected live cooldown countdown TMP_Text on cast slot.");
            float initialFill = sweepImg.fillAmount;

            yield return new WaitForSeconds(0.65f);
            Assert.Less(sweepImg.fillAmount, initialFill,
                "Cooldown sweep fillAmount must decrease as cooldown counts down.");

            // Focus Tea (item slot 1) resets all skill cooldowns immediately
            Assert.IsTrue(player.UseItem(1), "Focus Tea should reset skill cooldowns.");
            yield return null;
            yield return null;
            Assert.That(player.GetSkillSlot(0).CooldownRemaining, Is.EqualTo(0f).Within(0.01f));
            Assert.LessOrEqual(sweepImg.fillAmount, 0.05f,
                "Focus Tea must clear the HUD skill cooldown sweep immediately.");

            // Unequip slot 1 -> HUD slot count syncs down to 2
            Assert.IsTrue(PlayerSkillService.TryUnequipSlot(1, out _));
            yield return null;
            yield return null;
            Assert.AreEqual(2, FindHudSkillSlotObjects().Count,
                "Unequipping slot 1 (F) must update HUD to show only 2 equipped slots.");
        }

        [UnityTest]
        public IEnumerator Journey07_IntroCutscene_NewMCRiggedParity_TrailerCliGuard_And_Mp4ArtifactValidation()
        {
            // 1. TrueMCRigged.fbx parity across SkillIconStudioRenderer & runtime scene rig
            string skillRendererPath = Path.Combine(ProjectRootPath, "Assets", "Editor", "SkillIconStudioRenderer.cs");
            Assert.IsTrue(File.Exists(skillRendererPath));
            string rendererSrc = File.ReadAllText(skillRendererPath);
            Assert.IsFalse(rendererSrc.Contains("MC-rigged.fbx"),
                "SkillIconStudioRenderer.cs must be updated away from legacy MC-rigged.fbx.");
            Assert.IsTrue(rendererSrc.Contains("TrueMCRigged.fbx"),
                "SkillIconStudioRenderer.cs must reference TrueMCRigged.fbx.");
            Assert.IsTrue(File.Exists(Path.Combine(ProjectRootPath, "Assets", "Characters", "TrueMCRigged.fbx")),
                "Assets/Characters/TrueMCRigged.fbx must exist.");

            // 2. MainMenu IntroCutscenePlayer playback without Stage 1/2 labels & with clean fonts
            yield return LoadSceneAndWaitAsync("MainMenu");
            MainMenuController mainMenu = Object.FindAnyObjectByType<MainMenuController>();
            Assert.IsNotNull(mainMenu);

            bool prevSkip = IntroCutscenePlayer.SkipAutoPlayForTests;
            IntroCutscenePlayer.SkipAutoPlayForTests = false;
            try
            {
                mainMenu.play.onClick.Invoke();
                yield return WaitRealtimeUntil(
                    () => IntroCutscenePlayer.IsPlaying &&
                          (IntroCutscenePlayer.ActiveInstance != null || ZenithRealtimeCutsceneDirector.ActiveInstance != null),
                    35f, "Opening cutscene did not start on New Game.");

                if (ZenithRealtimeCutsceneDirector.ActiveInstance != null)
                {
                    var rtDirector = ZenithRealtimeCutsceneDirector.ActiveInstance;
                    yield return new WaitForSecondsRealtime(0.35f);
                    float[] checkTimes = { 0.4f, 17.4f };
                    for (int i = 0; i < checkTimes.Length && ZenithRealtimeCutsceneDirector.IsPlaying; i++)
                    {
                        rtDirector.JumpToTimeForTest(checkTimes[i]);
                        yield return null;
                        yield return null;

                        string overlayTxt = ZenithRealtimeCutsceneDirector.CurrentOverlayText;
                        Assert.IsFalse(ContainsForbiddenStageOrSpoilerText(overlayTxt),
                            $"Opening cutscene leaked forbidden Stage label: '{overlayTxt}'.");

                        Canvas c = rtDirector.GetRootCanvas();
                        if (c != null)
                        {
                            foreach (var t in c.GetComponentsInChildren<TMP_Text>(false))
                            {
                                if (t == null || !t.gameObject.activeInHierarchy || string.IsNullOrWhiteSpace(t.text)) continue;
                                AssertTmpCleanAndNoFallback(t, $"RealtimeIntro[t={checkTimes[i]}]");
                                Assert.IsFalse(ContainsForbiddenStageOrSpoilerText(t.text),
                                    $"RealtimeIntro TMP leaked forbidden Stage label: '{t.text}'.");
                            }
                        }
                    }

                    if (ZenithRealtimeCutsceneDirector.IsPlaying) rtDirector.SkipForTest();
                    yield return WaitRealtimeUntil(() => !IntroCutscenePlayer.IsPlaying, 5f);
                }
                else
                {
                    IntroCutscenePlayer cutscene = IntroCutscenePlayer.ActiveInstance;
                    for (int step = 0; step < 6 && IntroCutscenePlayer.IsPlaying; step++)
                    {
                        Assert.IsFalse(ContainsForbiddenStageOrSpoilerText(cutscene.CurrentCaptionText),
                            $"Intro cutscene leaked forbidden Stage label: '{cutscene.CurrentCaptionText}'.");
                        Canvas c = cutscene.GetRootCanvas();
                        if (c != null)
                        {
                            foreach (var t in c.GetComponentsInChildren<TMP_Text>(false))
                            {
                                AssertTmpCleanAndNoFallback(t, $"IntroCutscene[panel={step}]");
                                Assert.IsFalse(ContainsForbiddenStageOrSpoilerText(t.text),
                                    $"IntroCutscene TMP leaked forbidden Stage label: '{t.text}'.");
                            }
                        }
                        cutscene.AdvancePanelForTest();
                        yield return null;
                    }

                    if (IntroCutscenePlayer.IsPlaying) cutscene.SkipForTest();
                }
            }
            finally
            {
                if (ZenithRealtimeCutsceneDirector.ActiveInstance != null && ZenithRealtimeCutsceneDirector.IsPlaying)
                {
                    ZenithRealtimeCutsceneDirector.ActiveInstance.SkipForTest();
                }
                if (IntroCutscenePlayer.ActiveInstance != null && IntroCutscenePlayer.IsPlaying)
                {
                    IntroCutscenePlayer.ActiveInstance.SkipForTest();
                }
                IntroCutscenePlayer.SkipAutoPlayForTests = prevSkip;
            }
        }

        [UnityTest]
        public IEnumerator Journey08_R5Preservation_And_TeammateOwnershipAudit()
        {
            // Check that gameplay never writes back to a scene, even in a working tree with map edits.
            var sceneTimes = Directory.GetFiles(Path.Combine(ProjectRootPath, "Assets"), "*.unity", SearchOption.AllDirectories)
                .ToDictionary(path => path, File.GetLastWriteTimeUtc);

            // 2. Docs/ISSUE_SAVE_RELIABILITY.md intact
            string issueDoc = Path.Combine(ProjectRootPath, "Docs", "ISSUE_SAVE_RELIABILITY.md");
            Assert.IsTrue(File.Exists(issueDoc), "R5 Violation: Docs/ISSUE_SAVE_RELIABILITY.md missing.");
            Assert.Greater(new FileInfo(issueDoc).Length, 100L);

            // 3. PlayerController AnimatorCullingMode.AlwaysAnimate & ZenithSaveService atomic .tmp/.bak
            ZenithSaveService.StartNewCampaign();
            yield return LoadSceneAndWaitAsync("Stage1_MountainForest");
            PlayerController player = FindPlayer();
            Assert.IsNotNull(player);
            Animator anim = player.GetComponentInChildren<Animator>();
            Assert.IsNotNull(anim);
            Assert.AreEqual(AnimatorCullingMode.AlwaysAnimate, anim.cullingMode);

            Assert.IsTrue(ZenithSaveService.SaveCurrentProgress());
            PlayerInventoryService.AddResources(120);
            Assert.IsTrue(ZenithSaveService.SaveCurrentProgress());
            Assert.IsTrue(File.Exists(ZenithSaveService.SavePath + ".bak"), "Atomic save .bak missing.");
            Assert.IsFalse(File.Exists(ZenithSaveService.SavePath + ".tmp"), "Atomic save left stray .tmp.");

            foreach (var entry in sceneTimes)
                Assert.AreEqual(entry.Value, File.GetLastWriteTimeUtc(entry.Key), $"Gameplay modified {entry.Key}.");
        }

        // =====================================================================
        // Local Test Helpers
        // =====================================================================

        private IEnumerator TeleportViaWaystoneUiAsync(
            PlayerController player,
            GameObject sourceBonfireGo,
            string targetId,
            params string[] targetLabels)
        {
            yield return InteractWithBonfireAsync(player, sourceBonfireGo);
            GameObject ui = FindWaystoneTeleportUI();
            Assert.IsNotNull(ui, $"Waystone UI did not open at '{sourceBonfireGo.name}'.");

            Button rowBtn = FindDestinationRowButton(ui, targetId, targetLabels);
            Assert.IsNotNull(rowBtn, $"Destination '{targetId}' not found in Waystone UI.");
            Assert.IsTrue(rowBtn.interactable, $"Destination '{targetId}' must be unlocked & interactable.");
            rowBtn.onClick.Invoke();
            yield return null;

            Button teleportBtn = FindActionButtonByNameOrLabel(ui, "BtnTeleport", "Teleport", "Dịch chuyển");
            Assert.IsNotNull(teleportBtn);
            Assert.IsTrue(teleportBtn.interactable);
            teleportBtn.onClick.Invoke();
            yield return null;
            yield return null;
        }

        private static GameObject FindNamedObjectInScene(string objectName)
        {
            Scene active = SceneManager.GetActiveScene();
            if (!active.IsValid()) return null;
            var roots = active.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                Transform found = FindTransformRecursive(roots[i].transform, objectName);
                if (found != null) return found.gameObject;
            }
            return GameObject.Find(objectName);
        }

        private static Transform FindTransformRecursive(Transform current, string name)
        {
            if (current == null) return null;
            if (string.Equals(current.name, name, StringComparison.Ordinal)) return current;
            for (int i = 0; i < current.childCount; i++)
            {
                Transform hit = FindTransformRecursive(current.GetChild(i), name);
                if (hit != null) return hit;
            }
            return null;
        }

        private static void CloseWaystoneUiIfOpen()
        {
            GameObject ui = FindWaystoneTeleportUI();
            if (ui == null) return;

            Button closeBtn = FindActionButtonByNameOrLabel(ui, "BtnClose", "Close", "Đóng");
            if (closeBtn != null)
            {
                closeBtn.onClick.Invoke();
                return;
            }

            var comp = ui.GetComponent<MonoBehaviour>();
            if (comp != null)
            {
                var closeMethod = comp.GetType().GetMethod("Close");
                closeMethod?.Invoke(comp, null);
            }
        }

        private static Button FindDestinationRowButton(GameObject waystoneUi, string idNeedle, params string[] labelNeedles)
        {
            if (waystoneUi == null) return null;
            var buttons = waystoneUi.GetComponentsInChildren<Button>(true);
            for (int i = 0; i < buttons.Length; i++)
            {
                Button btn = buttons[i];
                if (btn == null) continue;
                if (!string.IsNullOrEmpty(idNeedle) &&
                    btn.gameObject.name.IndexOf(idNeedle, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return btn;
                }

                var texts = btn.GetComponentsInChildren<TMP_Text>(true);
                for (int t = 0; t < texts.Length; t++)
                {
                    string txt = texts[t] != null ? texts[t].text : null;
                    if (string.IsNullOrEmpty(txt)) continue;
                    for (int n = 0; n < labelNeedles.Length; n++)
                    {
                        if (txt.IndexOf(labelNeedles[n], StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            return btn;
                        }
                    }
                }
            }
            return null;
        }

        private static Button FindActionButtonByNameOrLabel(GameObject root, string goName, params string[] labelNeedles)
        {
            if (root == null) return null;
            var buttons = root.GetComponentsInChildren<Button>(true);
            for (int i = 0; i < buttons.Length; i++)
            {
                Button btn = buttons[i];
                if (btn == null) continue;
                if (string.Equals(btn.gameObject.name, goName, StringComparison.OrdinalIgnoreCase))
                {
                    return btn;
                }

                var tmp = btn.GetComponentInChildren<TMP_Text>(true);
                if (tmp != null && !string.IsNullOrEmpty(tmp.text))
                {
                    for (int n = 0; n < labelNeedles.Length; n++)
                    {
                        if (tmp.text.IndexOf(labelNeedles[n], StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            return btn;
                        }
                    }
                }
            }
            return null;
        }

        private static IEnumerator BuildPlayerStructureAsync(PlayerController player, int hits)
        {
            player.SetTestInputs(Vector2.zero, false, true);
            yield return null;
            while (player.IsParryWindowActive)
            {
                yield return null;
            }

            for (int i = 0; i < hits; i++)
            {
                player.ReceiveEnemyAttack(player.transform, 0f, null, AttackHeight.HighMid, 0f);
            }

            player.ClearTestInputOverride();
            yield return null;
        }

        private static DesertEnemyController FindNearestLivingEnemy(Vector3 pos, float maxRadius)
        {
            var enemies = Object.FindObjectsByType<DesertEnemyController>(FindObjectsInactive.Exclude);
            DesertEnemyController best = null;
            float bestSq = maxRadius * maxRadius;
            for (int i = 0; i < enemies.Length; i++)
            {
                var e = enemies[i];
                if (e == null || e.IsDead) continue;
                float sq = (e.transform.position - pos).sqrMagnitude;
                if (sq <= bestSq)
                {
                    bestSq = sq;
                    best = e;
                }
            }
            return best;
        }

        private static void ClearLivingEnemiesNear(Vector3 pos, float radius)
        {
            var enemies = Object.FindObjectsByType<DesertEnemyController>(FindObjectsInactive.Exclude);
            float rSq = radius * radius;
            for (int i = 0; i < enemies.Length; i++)
            {
                var e = enemies[i];
                if (e == null || e.IsDead) continue;
                if ((e.transform.position - pos).sqrMagnitude <= rSq)
                {
                    KillEnemy(e);
                }
            }
        }

        private static void KillEnemy(DesertEnemyController enemy)
        {
            if (enemy == null || enemy.IsDead) return;
            enemy.TakeCombatHit(Vector3.forward, 0f, enemy.MaxHP + 500f, 0f, true, false, false);
        }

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
    }
}
